using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;

// Preserve the exact data-bound callbacks observed in the first Linux AOT run.
static class AotPreserve {
    static bool Ignore(ICustomAttributeProvider member) {
        return member.CustomAttributes.Any(a => a.AttributeType.FullName=="System.Xml.Serialization.XmlIgnoreAttribute");
    }
    static void Add(SortedSet<string> rows,TypeDefinition type,MethodDefinition method) {
        rows.Add("["+type.Module.Assembly.Name.Name+"]"+type.FullName+"::"+method.Name);
    }
    static void VisitTypes(CustomAttribute a,Action<TypeReference> visit) {
        if(!a.AttributeType.FullName.StartsWith("System.Xml.Serialization.Xml",StringComparison.Ordinal))return;
        foreach(var x in a.ConstructorArguments)
            if(x.Value is TypeReference) visit((TypeReference)x.Value);
        foreach(var x in a.Properties)
            if(x.Argument.Value is TypeReference) visit((TypeReference)x.Argument.Value);
        foreach(var x in a.Fields)
            if(x.Argument.Value is TypeReference) visit((TypeReference)x.Argument.Value);
    }
    static DefaultAssemblyResolver ResolveFrom(string assemblyPath) {
        var resolver=new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(assemblyPath)));
        string pcData=Environment.GetEnvironmentVariable("PC_DATA");
        if(!String.IsNullOrEmpty(pcData))resolver.AddSearchDirectory(Path.Combine(pcData,"Managed"));
        return resolver;
    }
    static IEnumerable<TypeDefinition> WithNested(TypeDefinition type) {
        yield return type;
        foreach(var child in type.NestedTypes)
            foreach(var next in WithNested(child))yield return next;
    }
    static bool IsSaveType(TypeDefinition type,HashSet<string> baseTypes) {
        for(var t=type;t!=null;){
            if(baseTypes.Contains(t.FullName))return true;
            if(t.BaseType==null || t.BaseType.Scope!=type.Module)return false;
            t=type.Module.GetType(t.BaseType.FullName);
        }
        return false;
    }
    static bool IsSaveValue(TypeReference type) {
        if(type.IsArray||type.IsPrimitive)return true;
        switch(type.FullName){
            case "System.String":case "CircularBuffer":case "MovingAverage":
            case "DiseaseSimulator":case "RollingHistory":case "TemporalBuckets":return true;
        }
        try { return type.Resolve()?.IsEnum==true; }
        catch(AssemblyResolutionException){return false;}
    }
    static void AddSaveProperties(ModuleDefinition module,SortedSet<string> roots) {
        // GameSerializer.SerializeBase/UnserializeBase reflect over the public
        // instance properties of these snapshot objects. Its CanSerializeField
        // filter is primitive, enum, string, array, or an explicit state type.
        // Preserve the actual accessors, never a placeholder or an altered save.
        if(module.GetType("GameSerializer")==null)return; // synthetic XML fixture
        var types=new HashSet<string>(new[]{
            "BonusIcon","Vehicle","ActiveAbility","World","Disease","Vampire",
            "Country","GameStats","LocalGameStats","DiseaseSimulator","ReplayData",
            "ReplayData/DiseaseParameters","ReplayData/ReplayEvent","LocalDisease"
        },StringComparer.Ordinal);
        foreach(var type in module.Types.SelectMany(WithNested).Where(t=>IsSaveType(t,types))){
            foreach(var property in type.Properties){
                var get=property.GetMethod;
                var set=property.SetMethod;
                if(get==null||set==null||get.IsStatic||set.IsStatic||(!get.IsPublic&&!set.IsPublic)
                    ||property.Parameters.Count!=0||!IsSaveValue(property.PropertyType))continue;
                Add(roots,type,get);Add(roots,type,set);
            }
        }
        if(!roots.Contains("[Assembly-CSharp]SPCountry::get_closedBorderOpacity"))
            throw new InvalidDataException("AOT save roots are missing the observed SPCountry getter");
    }
    static void Main(string[] args) {
        if(args.Length!=4)throw new ArgumentException("Expected bound Assembly-CSharp.dll and fresh preserve-list, attribute-anchor and assembly paths");
        using(var resolver=ResolveFrom(args[0]))
        using(var mod=ModuleDefinition.ReadModule(args[0],new ReaderParameters { AssemblyResolver=resolver })) {
            if(mod.Assembly.Name.Name!="Assembly-CSharp")throw new InvalidDataException("Expected the bound game assembly");
            var roots=new SortedSet<string>(StringComparer.Ordinal);
            var visited=new HashSet<string>(StringComparer.Ordinal);
            var xmlAttributes=new SortedSet<string>(StringComparer.Ordinal);
            int explicitXmlIgnores=0;
            var ignoreCtor=mod.GetType("ParameterCondition").Fields
                .SelectMany(f=>f.CustomAttributes)
                .First(a=>a.AttributeType.FullName=="System.Xml.Serialization.XmlIgnoreAttribute").Constructor;
            Action<TypeReference> visit=null;
            Action<CustomAttribute> readAttribute=a=>{
                var name=a.AttributeType.FullName;
                if(name.StartsWith("System.Xml.Serialization.Xml",StringComparison.Ordinal)
                    && name.EndsWith("Attribute",StringComparison.Ordinal)) {
                    if(name.Any(ch=>!(char.IsLetterOrDigit(ch)||ch=='.'||ch=='_')))
                        throw new InvalidDataException("Unexpected XML attribute name");
                    xmlAttributes.Add(name);
                    // Attribute names and their constructor bodies are retained
                    // independently by the .NET reference emitter. The AOT
                    // SDK resolves System.Xml's forwarded types in Private.Xml.
                    roots.Add("[System.Private.Xml]"+name+"::.ctor");
                    foreach(var property in a.Properties){
                        if(property.Name.Any(ch=>!(char.IsLetterOrDigit(ch)||ch=='_')))
                            throw new InvalidDataException("Unexpected XML attribute property");
                        roots.Add("[System.Private.Xml]"+name+"::set_"+property.Name);
                    }
                }
                VisitTypes(a,visit);
            };
            visit=reference=>{
                var generic=reference as GenericInstanceType;
                if(generic!=null)foreach(var a in generic.GenericArguments)visit(a);
                var shape=reference as TypeSpecification;
                var type=mod.GetType(shape==null?reference.FullName:shape.ElementType.FullName);
                if(type==null || !visited.Add(type.FullName)||type.IsInterface)return;
                foreach(var a in type.CustomAttributes)readAttribute(a);
                if(type.IsEnum){
                    foreach(var f in type.Fields.Where(f=>f.IsLiteral))
                        foreach(var a in f.CustomAttributes)readAttribute(a);
                    return;
                }
                foreach(var c in type.Methods.Where(m=>m.IsConstructor&&!m.IsStatic&&m.IsPublic&&m.Parameters.Count==0))
                    Add(roots,type,c);
                foreach(var f in type.Fields.Where(f=>f.IsPublic&&!f.IsStatic)){
                    // Mono and desktop CoreLib exclude NotSerialized fields
                    // here. dn2cpp's FieldInfo preserves the flag but its
                    // serializer reflection bridge doesn't exclude it. Spell
                    // out the same exclusion in the private AOT copy only.
                    if(f.IsNotSerialized&&!Ignore(f)){
                        f.CustomAttributes.Add(new CustomAttribute(ignoreCtor));
                        explicitXmlIgnores++;
                    }
                    foreach(var a in f.CustomAttributes)readAttribute(a);
                    if(!Ignore(f))visit(f.FieldType);
                }
                foreach(var p in type.Properties.Where(p=>p.GetMethod!=null&&p.GetMethod.IsPublic&&
                    p.SetMethod!=null&&p.SetMethod.IsPublic&&p.Parameters.Count==0)){
                    foreach(var a in p.CustomAttributes)readAttribute(a);
                    if(Ignore(p))continue;
                    Add(roots,type,p.GetMethod);Add(roots,type,p.SetMethod);visit(p.PropertyType);
                }
            };
            var schema=mod.GetType("AllEvents");
            if(schema==null)throw new InvalidDataException("Missing AllEvents XML model");
            visit(schema);
            foreach(var pair in new[]{
                new[]{"Country","continent","landArea"},
                new[]{"SPCountry","airport","apeOriginalPopulation","baseInfluence","basePopulationDensity","importance","presimSteps"}}) {
                var country=mod.GetType(pair[0]);
                if(country==null)throw new InvalidDataException("Missing "+pair[0]);
                foreach(string name in pair.Skip(1)){
                    var prop=country.Properties.Single(p=>p.Name==name&&p.SetMethod!=null);
                    Add(roots,country,prop.SetMethod);
                }
            }
            if(!roots.Contains("[Assembly-CSharp]GameEvent::.ctor"))throw new InvalidDataException("Missing public GameEvent constructor");
            int beforeSaveRoots=roots.Count;
            AddSaveProperties(mod,roots);
            if(!xmlAttributes.Contains("System.Xml.Serialization.XmlIgnoreAttribute"))
                throw new InvalidDataException("Expected XmlIgnore in the event schema");
            // dn2cpp may keep attribute type names but omit the actual reflection
            // rows and factories unless the app names their CLR types. Root
            // these metadata demands in the AOT-only stage, without changing
            // the loader, attributes, or authored event XML at runtime.
            roots.Add("[ChocolateCake.AotXmlMetadata]AotXmlMetadata::Keep");
            using(var output=new StreamWriter(new FileStream(args[2],FileMode.CreateNew,FileAccess.Write))){
                output.WriteLine("public static class AotXmlMetadata {");
                output.WriteLine("public static bool Keep(System.Reflection.MemberInfo member) {");
                output.WriteLine("bool present=false;");
                foreach(string name in xmlAttributes)
                    output.WriteLine("present |= System.Attribute.IsDefined(member,typeof("+name+"));");
                output.WriteLine("return present; } }");
            }
            using(var output=new StreamWriter(new FileStream(args[1],FileMode.CreateNew,FileAccess.Write)))
                foreach(string line in roots)output.WriteLine(line);
            using(var output=new FileStream(args[3],FileMode.CreateNew,FileAccess.Write))mod.Write(output);
            Console.WriteLine("AOT reflection roots: "+roots.Count+"; XML attribute types: "+xmlAttributes.Count+
                "; explicit NotSerialized exclusions: "+explicitXmlIgnores+
                "; save accessor roots added: "+(roots.Count-beforeSaveRoots-1));
        }
    }
}

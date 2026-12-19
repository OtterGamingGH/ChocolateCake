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
    static void Main(string[] args) {
        if(args.Length!=2)throw new ArgumentException("Expected bound Assembly-CSharp.dll and fresh preserve-list path");
        using(var mod=ModuleDefinition.ReadModule(args[0])) {
            if(mod.Assembly.Name.Name!="Assembly-CSharp")throw new InvalidDataException("Expected the bound game assembly");
            var roots=new SortedSet<string>(StringComparer.Ordinal);
            var visited=new HashSet<string>(StringComparer.Ordinal);
            Action<TypeReference> visit=null;
            visit=reference=>{
                var generic=reference as GenericInstanceType;
                if(generic!=null)foreach(var a in generic.GenericArguments)visit(a);
                var shape=reference as TypeSpecification;
                var type=mod.GetType(shape==null?reference.FullName:shape.ElementType.FullName);
                if(type==null || !visited.Add(type.FullName)||type.IsEnum||type.IsInterface)return;
                foreach(var c in type.Methods.Where(m=>m.IsConstructor&&!m.IsStatic&&m.IsPublic&&m.Parameters.Count==0))
                    Add(roots,type,c);
                foreach(var f in type.Fields.Where(f=>f.IsPublic&&!f.IsStatic&&!Ignore(f))){
                    visit(f.FieldType);foreach(var a in f.CustomAttributes)VisitTypes(a,visit);
                }
                foreach(var p in type.Properties.Where(p=>p.GetMethod!=null&&p.GetMethod.IsPublic&&
                    p.SetMethod!=null&&p.SetMethod.IsPublic&&p.Parameters.Count==0&&!Ignore(p))){
                    Add(roots,type,p.GetMethod);Add(roots,type,p.SetMethod);visit(p.PropertyType);
                    foreach(var a in p.CustomAttributes)VisitTypes(a,visit);
                }
                foreach(var a in type.CustomAttributes)VisitTypes(a,visit);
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
            using(var output=new StreamWriter(new FileStream(args[1],FileMode.CreateNew,FileAccess.Write)))
                foreach(string line in roots)output.WriteLine(line);
            Console.WriteLine("AOT reflection preservation roots: "+roots.Count);
        }
    }
}

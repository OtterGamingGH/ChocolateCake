#!/usr/bin/env bash
# Verify that the private AOT staging pass makes XML exclusion explicit only
# on reachable public runtime-only fields, without requiring the game.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
tools="$here/../tools"
: "${CECIL:?set CECIL to Mono.Cecil 0.11 DLL}"
CECIL=$(realpath "$CECIL")
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
cd "$work"
cat > Model.cs <<'CS'
using System;
using System.Reflection;
using System.Xml.Serialization;
[XmlRoot("Game")]
public class AllEvents {
    [XmlArray("Events"), XmlArrayItem("Event")]
    public GameEvent[] gameEvents { get; set; }
}
public class GameEvent {
    public ParameterCondition condition { get; set; }
}
public class ParameterCondition {
    [XmlIgnore] public FieldInfo authored;
    [NonSerialized] public FieldInfo runtimeField;
    [NonSerialized] private FieldInfo hiddenField;
    [XmlAttribute] public string Value { get; set; }
}
public class OutsideSchema {
    [NonSerialized] public FieldInfo runtimeField;
}
public class Country {
    public string continent { get; set; }
    public double landArea { get; set; }
}
public class SPCountry {
    public bool airport { get; set; }
    public long apeOriginalPopulation { get; set; }
    public int baseInfluence { get; set; }
    public int basePopulationDensity { get; set; }
    public int importance { get; set; }
    public int presimSteps { get; set; }
}
CS
cat > Check.cs <<'CS'
using System;
using System.Linq;
using Mono.Cecil;
static class Check {
    static int Count(ModuleDefinition m, string type, string field) =>
        m.GetType(type).Fields.Single(f=>f.Name==field).CustomAttributes.Count(
            a=>a.AttributeType.FullName=="System.Xml.Serialization.XmlIgnoreAttribute");
    static void Require(bool good) {
        if(!good)throw new Exception("Unexpected schema exclusion change");
    }
    static void Main(string[] args) {
        using(var a=ModuleDefinition.ReadModule(args[0]))
        using(var b=ModuleDefinition.ReadModule(args[1])) {
            Require(Count(a,"ParameterCondition","runtimeField")==0);
            Require(Count(b,"ParameterCondition","runtimeField")==1);
            Require(Count(b,"ParameterCondition","authored")==1);
            Require(Count(b,"ParameterCondition","hiddenField")==0);
            Require(Count(b,"OutsideSchema","runtimeField")==0);
            Require(b.GetType("ParameterCondition").Fields.Single(f=>f.Name=="runtimeField").IsNotSerialized);
            Require(Count(b,"ParameterCondition","<Value>k__BackingField")==0);
            Console.WriteLine("AOT_XML_STAGE_PASS");
        }
    }
}
CS
cp "$CECIL" Mono.Cecil.dll
bash "$tools/dn2cpp-host-csc.sh" "$work/Assembly-CSharp.dll" -target:library "$work/Model.cs"
bash "$tools/dn2cpp-host-csc.sh" "$work/AotPreserve.dll" -r:"$CECIL" "$tools/AotPreserve.cs"
bash "$tools/dn2cpp-host-csc.sh" "$work/Check.dll" -r:"$CECIL" "$work/Check.cs"
before=$(sha256sum Assembly-CSharp.dll)
dotnet AotPreserve.dll Assembly-CSharp.dll preserve.txt XmlMetadata.cs staged.dll
test "$(sha256sum Assembly-CSharp.dll)" = "$before"
dotnet Check.dll Assembly-CSharp.dll staged.dll

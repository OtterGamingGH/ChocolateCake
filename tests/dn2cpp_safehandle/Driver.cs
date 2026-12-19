using Dn2Cpp;
return TranspileDriver.Run(new TranspileOptions {
  Input=args[0], OutDir=args[1], AutoRef=true, UseILDiet=false
});

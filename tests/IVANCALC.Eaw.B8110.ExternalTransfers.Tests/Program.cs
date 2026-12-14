using IVANCALC.Eaw.Validation.ExternalTransfers;
static void Near(double a,double b,double tol=1e-8){if(Math.Abs(a-b)>tol)throw new Exception($"Expected {b:G17}, got {a:G17}");}
var efh=H5056RecoverableDhwTransferMaterializer.Create("EFH",192.0); Near(efh.January,268.1828352);
var mfh=H5056RecoverableDhwTransferMaterializer.Create("MFH",2944.5858); Near(mfh.January,993.7341044467202);
var nwg=H5056RecoverableDhwTransferMaterializer.Create("NWG",3033.8676); Near(nwg.January,1191.1993285489923);
Near(H5059LightingTransferMaterializer.Variant2SpecificBelEb(),12.48683101851852,1e-12);
var light=H5059LightingTransferMaterializer.Create(2,3033.8676); Near(light.January,3239.100435823204,1e-9); Near(light.ToArray().Sum(),37883.39205375834,1e-8);
Console.WriteLine("B 8110 external validation transfer tests PASS");

using System;
using System.Management;
class Probe {
 static void Main() {
  try {
   ConnectionOptions o = new ConnectionOptions();
   o.Authentication = AuthenticationLevel.Default;
   o.Impersonation = ImpersonationLevel.Impersonate;
   o.EnablePrivileges = false;
   o.Timeout = TimeSpan.FromSeconds(10);
   ManagementScope s = new ManagementScope("\\\\.\\root\\wmi", o);
   s.Connect();
   Console.WriteLine("scope connected");
   ManagementPath mp = new ManagementPath("LENOVO_GAMEZONE_DATA");
   ManagementClass mc = new ManagementClass(s, mp, null);
   mc.Get();
   Console.WriteLine("class got path=" + mc.Path.Path + " classpath=" + mc.ClassPath.Path);
   foreach (PropertyData pd in mc.Properties) Console.WriteLine("prop " + pd.Name + " = " + pd.Value);
   foreach (MethodData md in mc.Methods) if (md.Name == "GetThermalMode" || md.Name == "SetSmartFanMode" || md.Name == "GetSmartFanMode" || md.Name == "GetPowerChargeMode") {
    Console.WriteLine("method " + md.Name + " origin=" + md.Origin + " in=" + (md.InParameters==null?"null":md.InParameters.Properties.Count.ToString()) + " out=" + (md.OutParameters==null?"null":md.OutParameters.Properties.Count.ToString()));
    try { ManagementBaseObject ip = mc.GetMethodParameters(md.Name); Console.WriteLine("  GetMethodParameters " + (ip==null?"null":ip.Properties.Count.ToString())); } catch(Exception ex) { Console.WriteLine("  GetMethodParameters ERR " + ex.Message + " hr=" + (ex.InnerException==null?0:ex.InnerException.HResult)); }
   }
   foreach (string name in new string[]{"GetThermalMode","GetSmartFanMode","GetPowerChargeMode"}) {
    try {
     ManagementBaseObject ip = mc.GetMethodParameters(name);
     ManagementBaseObject op = mc.InvokeMethod(name, ip, null);
     Console.WriteLine(name + " => ret=" + op["ReturnValue"]);
     foreach (PropertyData p in op.Properties) Console.WriteLine("   " + p.Name + " = " + p.Value);
    } catch(Exception ex) { Console.WriteLine(name + " INVOKE ERR " + ex.ToString()); }
   }
  } catch(Exception ex) { Console.WriteLine("OUTER " + ex.ToString()); }
 }
}
using System;
using System.IO;
using System.Management;
using System.Security.Principal;
using System.Text;
class ReadOnce {
 static StringBuilder log=new StringBuilder();
 static void W(string s){log.AppendLine(s);Console.WriteLine(s);}
 static void Main(){
  string outp=@"F:\vibe-coding\legion-zone-re\elevated_read.txt";
  try{
   WindowsPrincipal p=new WindowsPrincipal(WindowsIdentity.GetCurrent()); W("time="+DateTime.Now.ToString("o")); W("user="+WindowsIdentity.GetCurrent().Name+" elevatedAdmin="+p.IsInRole(WindowsBuiltInRole.Administrator));
   ConnectionOptions o=new ConnectionOptions(); o.Impersonation=ImpersonationLevel.Impersonate; o.EnablePrivileges=true; o.Timeout=TimeSpan.FromSeconds(8);
   ManagementScope s=new ManagementScope("\\\\.\\root\\wmi",o); s.Connect();
   ManagementClass mc=new ManagementClass(s,new ManagementPath("LENOVO_GAMEZONE_DATA"),null); mc.Get();
   W("class="+mc.Path.Path);
   string[] names={"GetThermalMode","GetSmartFanMode","GetPowerChargeMode","GetSmartFanSetting","GetIntelligentSubMode"};
   foreach(string name in names){
    try{ ManagementBaseObject op=mc.InvokeMethod(name,mc.GetMethodParameters(name),null); W(name+" ret="+op["ReturnValue"]+" Data="+op["Data"]); }
    catch(Exception ex){ W(name+" ERR "+ex.Message); }
   }
   try{ ManagementClass mc2=new ManagementClass(s,new ManagementPath("LENOVO_OTHER_METHOD"),null); mc2.Get(); W("class2="+mc2.Path.Path); foreach(MethodData md in mc2.Methods){ if(md.Name.IndexOf("Support",StringComparison.OrdinalIgnoreCase)>=0 || md.Name.IndexOf("Thermal",StringComparison.OrdinalIgnoreCase)>=0){ W(" method "+md.Name+" in="+(md.InParameters==null?"null":md.InParameters.Properties.Count.ToString())+" out="+(md.OutParameters==null?"null":md.OutParameters.Properties.Count.ToString())); foreach(PropertyData pp in md.InParameters.Properties) W("   in "+pp.Name+" "+pp.Type); foreach(PropertyData pp in md.OutParameters.Properties) W("   out "+pp.Name+" "+pp.Type); } } }catch(Exception ex){W("class2 ERR "+ex.ToString());}
  }catch(Exception ex){W("OUTER "+ex.ToString());}
  File.WriteAllText(outp,log.ToString(),Encoding.UTF8);
 }
}
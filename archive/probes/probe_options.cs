using System;
using System.Management;
class ProbeOptions {
 static void Main() {
  AuthenticationLevel[] al={AuthenticationLevel.Default,AuthenticationLevel.Call,AuthenticationLevel.Packet,AuthenticationLevel.PacketIntegrity,AuthenticationLevel.PacketPrivacy,AuthenticationLevel.Connect,AuthenticationLevel.None};
  ImpersonationLevel[] il={ImpersonationLevel.Impersonate,ImpersonationLevel.Delegate,ImpersonationLevel.Identify};
  foreach(bool priv in new bool[]{false,true}) foreach(AuthenticationLevel a in al) foreach(ImpersonationLevel i in il) {
   try {
    ConnectionOptions o=new ConnectionOptions(); o.Authentication=a; o.Impersonation=i; o.EnablePrivileges=priv; o.Timeout=TimeSpan.FromSeconds(5);
    ManagementScope s=new ManagementScope("\\\\.\\root\\wmi",o); s.Connect();
    ManagementClass mc=new ManagementClass(s,new ManagementPath("LENOVO_GAMEZONE_DATA"),null); mc.Get();
    ManagementBaseObject op=mc.InvokeMethod("GetThermalMode",mc.GetMethodParameters("GetThermalMode"),null);
    Console.WriteLine("OK priv="+priv+" auth="+a+" imp="+i+" return="+op["ReturnValue"]+" Data="+op["Data"]);
   } catch(Exception ex) { ManagementException me=ex as ManagementException; string code=me==null?ex.GetType().Name:me.ErrorCode.ToString(); Console.WriteLine("FAIL priv="+priv+" auth="+a+" imp="+i+" => "+code+" | "+ex.Message.Split('\n')[0]); }
  }
 }
}
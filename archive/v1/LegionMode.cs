using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Management;
using System.Text;
using System.Threading;

class LegionMode {
 const string WmiNamespace = @"root\wmi";
 const string WmiClass = "LENOVO_GAMEZONE_DATA";
 static StreamWriter logWriter;
 static readonly Dictionary<string,uint> Modes = new Dictionary<string,uint>(StringComparer.OrdinalIgnoreCase) {
  {"quiet",1},{"silent",1},{"balanced",2},{"balance",2},{"performance",3},{"beast",3},{"extreme",224}
 };
 static string SnapshotPath {
  get {
   string dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
   return Path.Combine(Path.Combine(dir,"LegionMode"),"snapshot.txt");
  }
 }
 class State {
  public uint Thermal; public uint SmartFan; public uint Charge;
  public uint Effective { get { return Charge == 1 ? SmartFan : Thermal; } }
 }
 static void Say(string s) { if (logWriter != null) { logWriter.WriteLine(s); logWriter.Flush(); } try { Console.WriteLine(s); } catch (IOException) { } }
 static string ModeName(uint v) {
  switch(v) { case 1: return "quiet"; case 2: return "balanced"; case 3: return "performance"; case 224: return "extreme"; case 255: return "custom"; default: return "unknown"; }
 }
 static ManagementScope Connect() {
  ConnectionOptions o = new ConnectionOptions();
  o.Impersonation = ImpersonationLevel.Impersonate;
  o.EnablePrivileges = true;
  o.Timeout = TimeSpan.FromSeconds(8);
  ManagementScope scope = new ManagementScope(@"\\.\" + WmiNamespace, o);
  scope.Connect();
  return scope;
 }
 static ManagementObject Instance(ManagementScope scope) {
  ManagementClass mc = new ManagementClass(scope, new ManagementPath(WmiClass), null);
  mc.Get();
  ManagementObject last = null;
  foreach (ManagementObject item in mc.GetInstances()) { last = item; }
  if (last == null) throw new InvalidOperationException("No LENOVO_GAMEZONE_DATA instance is available.");
  return last;
 }
 static uint ReadNumber(ManagementObject instance, string method) {
  using (ManagementBaseObject result = instance.InvokeMethod(method, null, null)) {
   if (result == null) throw new InvalidOperationException(method + " returned no result.");
   object ret = null; object data = null; string names = "";
   foreach (PropertyData p in result.Properties) { names += p.Name + " "; if (p.Name == "ReturnValue") ret = p.Value; if (p.Name == "Data") data = p.Value; }
   if (ret != null && !Convert.ToBoolean(ret, CultureInfo.InvariantCulture)) throw new InvalidOperationException(method + " returned false.");
   if (data == null) throw new InvalidOperationException(method + " returned no Data. Properties: " + names);
   return Convert.ToUInt32(data, CultureInfo.InvariantCulture);
  }
 }
 static State ReadState(ManagementObject instance) {
  State s = new State();
  s.Thermal = ReadNumber(instance,"GetThermalMode");
  s.SmartFan = ReadNumber(instance,"GetSmartFanMode");
  s.Charge = ReadNumber(instance,"GetPowerChargeMode");
  return s;
 }
 static string WriteMode(ManagementObject instance, uint target) {
  using (ManagementBaseObject input = instance.GetMethodParameters("SetSmartFanMode")) {
   if (input == null) throw new InvalidOperationException("SetSmartFanMode input parameters are unavailable.");
   input["Data"] = target;
   using (ManagementBaseObject result = instance.InvokeMethod("SetSmartFanMode", input, null)) {
    if (result == null) return "result-object=<absent>";
    object ret = null; string names = "";
    foreach (PropertyData p in result.Properties) { names += p.Name + " "; if (p.Name == "ReturnValue") ret = p.Value; }
    return "properties=" + names + " ReturnValue=" + (ret == null ? "<absent>" : ret.ToString());
   }
  }
 }
 static void PrintState(State s, string prefix) {
  Say(prefix + " thermal=" + s.Thermal + " (" + ModeName(s.Thermal) + "), smartFan=" + s.SmartFan + " (" + ModeName(s.SmartFan) + "), powerCharge=" + s.Charge + ", effective=" + s.Effective + " (" + ModeName(s.Effective) + ")");
 }
 static bool Elevated() { return new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); }
 static int Status() {
  ManagementScope scope = Connect(); using (ManagementObject mo = Instance(scope)) { State s = ReadState(mo); PrintState(s,"STATUS"); return 0; }
 }
 static int SaveSnapshot(State s, bool overwrite) {
  string path = SnapshotPath;
  if (!overwrite && File.Exists(path)) { Say("SNAPSHOT_EXISTS " + path); return 0; }
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  string text = "version=1\nsavedAt=" + DateTime.Now.ToString("o",CultureInfo.InvariantCulture) + "\nthermal=" + s.Thermal + "\nsmartFan=" + s.SmartFan + "\npowerCharge=" + s.Charge + "\n";
  string temp = path + ".tmp";
  File.WriteAllText(temp,text,Encoding.ASCII);
  if (File.Exists(path)) File.Delete(path);
  File.Move(temp,path);
  Say("SNAPSHOT_SAVED " + path);
  PrintState(s,"SNAPSHOT");
  return 0;
 }
 static Dictionary<string,string> LoadSnapshot() {
  string path = SnapshotPath;
  if (!File.Exists(path)) throw new InvalidOperationException("No snapshot exists. Run backup first or change a mode once to create one automatically.");
  Dictionary<string,string> d = new Dictionary<string,string>();
  foreach (string raw in File.ReadAllLines(path,Encoding.ASCII)) { int i=raw.IndexOf('='); if(i>0)d[raw.Substring(0,i)]=raw.Substring(i+1); }
  if (!d.ContainsKey("version") || d["version"]!="1") throw new InvalidOperationException("Unsupported or corrupt snapshot.");
  return d;
 }
 static uint ParseSnapshotMode(Dictionary<string,string> d,string key) {
  uint v; if(!d.ContainsKey(key) || !uint.TryParse(d[key],NumberStyles.None,CultureInfo.InvariantCulture,out v)) throw new InvalidOperationException("Invalid snapshot field: " + key);
  if(v!=1 && v!=2 && v!=3 && v!=224 && v!=255) throw new InvalidOperationException("Snapshot contains an unsupported mode value.");
  return v;
 }
 static int Apply(uint target, bool restoring) {
  ManagementScope scope = Connect(); using (ManagementObject mo = Instance(scope)) {
   State before = ReadState(mo);
   PrintState(before,"BEFORE");
   if (!restoring) { if(!File.Exists(SnapshotPath)) SaveSnapshot(before,false); if ((target==3 || target==224) && before.Charge==2) { Say("REFUSED restricted power state (powerCharge=2); connect the original power adapter before using performance or extreme."); return 7; } }
   if (before.Effective == target) { PrintState(before,"VERIFIED (no write needed)"); return 0; }
   string writeInfo = WriteMode(mo,target);
   Say("WRITE_INVOKED SetSmartFanMode Data=" + target + " " + writeInfo + " (success is decided only by readback)");
   State after = null;
   for(int i=0;i<12;i++) { Thread.Sleep(200); after=ReadState(mo); if(after.SmartFan==target && after.Thermal==target) break; }
   PrintState(after,"READBACK");
   bool readback = restoring ? (after.SmartFan==target) : (after.SmartFan==target && after.Thermal==target);
   if (!readback) { Say("VERIFY_FAILED expected " + target + " but readback differed."); return 6; }
   Say("VERIFIED mode=" + target + " (" + ModeName(target) + ")");
   return 0;
  }
 }
 static int Restore() {
  Dictionary<string,string> d=LoadSnapshot();
  uint original=ParseSnapshotMode(d,"smartFan");
  Say("RESTORING original smartFan=" + original + " (" + ModeName(original) + "), savedAt=" + (d.ContainsKey("savedAt")?d["savedAt"]:"unknown"));
  return Apply(original,true);
 }
 static int Usage() { Say("Usage: LegionMode.exe [status|quiet|balanced|performance|extreme|backup|restore]"); return 2; }
 static int Main(string[] args) {
  try { Console.OutputEncoding = Encoding.UTF8; } catch (IOException) { }
  List<string> rest = new List<string>();
  for(int i=0;i<args.Length;i++){ if(args[i]=="--log" && i+1<args.Length){ logWriter=new StreamWriter(args[++i],false,new UTF8Encoding(false)); } else rest.Add(args[i]); }
  if(logWriter!=null){ logWriter.WriteLine("BOOT args=" + String.Join(" ",rest.ToArray())); logWriter.Flush(); }
  try {
   if(!Elevated()){ Say("ERROR This tool must run elevated (Administrator) to access Lenovo firmware WMI."); return 3; }
   if(rest.Count==0) return Usage();
   string cmd=rest[0].ToLowerInvariant();
   if(cmd=="status"||cmd=="get") return Status();
   if(cmd=="backup") { ManagementScope s=Connect(); using(ManagementObject mo=Instance(s)) return SaveSnapshot(ReadState(mo),true); }
   if(cmd=="restore") return Restore();
   uint target; if(Modes.TryGetValue(cmd,out target)) return Apply(target,false);
   return Usage();
  } catch(Exception ex) {
   Exception e=ex; while(e.InnerException!=null)e=e.InnerException;
   Say("ERROR " + ex.GetType().Name + ": " + ex.Message + " | base: " + e.GetType().Name + ": " + e.Message); Say(ex.StackTrace);
   return 3;
  } finally { if(logWriter!=null)logWriter.Dispose(); }
 }
}
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: AssemblyTitle("Phonon SAPI")]
[assembly: AssemblyVersion(PhononSapi.App.Version + ".0")]
[assembly: AssemblyFileVersion(PhononSapi.App.Version + ".0")]

namespace PhononSapi {
    public sealed class Voice {
        public string id { get; set; }
        public string name { get; set; }
        public string locale { get; set; }
        public string language { get; set; }
        public string lcid { get; set; }
        public string gender { get; set; }
        public string legacyId { get; set; }
        public override string ToString() { return name + " (" + App.LanguageName(locale) + ")"; }
    }
    public sealed class LanguageChoice {
        public string Locale;
        public override string ToString() { return Locale==null?InterfaceText.Get("All languages"):App.LanguageName(Locale); }
    }
    public sealed class Preferences {
        public string AppLanguage = "";
        public bool Gpu = true;
        public string GraphicsAdapter = "";
        public int VoiceVariation;
        public string Interval = "daily";
        public DateTime LastCheck = DateTime.MinValue;
        public string LastStartupUpdateNotice = "";
        public string Voice = "";
        public int ControlScale = 2;
        public int Rate = 50;
        public int Pitch = 50;
        public int Volume = 100;
        public bool VolumeBoost;
        public int TrebleGain;
        public int PauseLength;
        public bool SmoothSayAll;
        public bool PlayOnVoiceChange;
        public string ReadingFallback = "";
    }
    public static class App {
        public const string Version = "2.0.17";
        internal const string UpgradeCode = "{7688E43D-5355-50FC-AFF3-541E76F34049}";
        internal const string SoftwareUrl = "https://onj.me/software";
        internal const string DonationUrl = "https://onj.me/donate";
        internal const string GradiumUrl = "https://gradium.ai/";
        public const string ClassId = "{5261CA16-3C40-4AD8-8EC6-4D4650485341}";
        public const string ProductKey = @"Software\Onj\PhononSAPI";
        public const string Tokens = @"SOFTWARE\Microsoft\Speech\Voices\Tokens";
        public static readonly string Folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        public static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhononSAPI");
        public static readonly string InstallRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PhononSAPI");
        public static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 2 * 1024 * 1024 };
        public static string PreferencesFile { get { return Path.Combine(Data, "settings.json"); } }
        public static void Log(string message) {
            try {
                Directory.CreateDirectory(Data);
                string file = Path.Combine(Data,"PhononSAPI.log");
                if (File.Exists(file) && new FileInfo(file).Length > 256 * 1024) {
                    if(File.Exists(file+".old")) File.Delete(file+".old");
                    File.Move(file, file + ".old");
                }
                File.AppendAllText(file, DateTime.UtcNow.ToString("o") + " " + message + Environment.NewLine);
            } catch { }
        }
        public static Preferences LoadPreferences() {
            try { return ParsePreferences(File.ReadAllText(PreferencesFile)); }
            catch { return new Preferences(); }
        }
        internal static Preferences ParsePreferences(string json) {
            var fields=Json.Deserialize<Dictionary<string,object>>(json);
            var result=Json.Deserialize<Preferences>(json) ?? new Preferences();
            if(fields!=null && !fields.ContainsKey("ControlScale")) {
                result.Rate=(fields.ContainsKey("Rate")?Math.Max(-10,Math.Min(10,Convert.ToInt32(fields["Rate"],CultureInfo.InvariantCulture))):0)*5+50;
                result.Pitch=(fields.ContainsKey("Pitch")?Math.Max(-10,Math.Min(10,Convert.ToInt32(fields["Pitch"],CultureInfo.InvariantCulture))):0)*5+50;
            }
            result.ControlScale=2;
            result.Rate=Math.Max(0,Math.Min(100,result.Rate));result.Pitch=Math.Max(0,Math.Min(100,result.Pitch));
            result.Volume=Math.Max(0,Math.Min(100,result.Volume));
            if(result.PauseLength<0 || result.PauseLength>2)result.PauseLength=0;
            if(result.TrebleGain!=3 && result.TrebleGain!=6)result.TrebleGain=0;
            if(result.VoiceVariation<0 || result.VoiceVariation>2)result.VoiceVariation=0;
            if(!GraphicsChoice.ValidId(result.GraphicsAdapter))result.GraphicsAdapter="";
            return result;
        }
        internal static int ToSapiControl(int percent) {
            return (int)Math.Round((Math.Max(0,Math.Min(100,percent))-50)/5.0,MidpointRounding.AwayFromZero);
        }
        internal static string ReadDiagnostics(string folder) {
            const int MaximumTailBytes=64*1024;
            var result=new StringBuilder();
            foreach(string name in new[]{"PhononSAPI.log","host.log","sapi-trace.log"}) {
                result.AppendLine(name);result.AppendLine(new string('-',name.Length));
                try {
                    using(var file=new FileStream(Path.Combine(folder,name),FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                        int count=(int)Math.Min(MaximumTailBytes,file.Length);byte[] bytes=new byte[count];
                        long start=file.Length-count;file.Seek(start,SeekOrigin.Begin);int received=0;
                        while(received<count){int n=file.Read(bytes,received,count-received);if(n==0)break;received+=n;}
                        string tail=Encoding.UTF8.GetString(bytes,0,received);
                        if(start>0){int line=tail.IndexOf('\n');if(line>=0)tail=tail.Substring(line+1);}
                        result.AppendLine(tail);
                    }
                } catch(FileNotFoundException){result.AppendLine("No log has been written yet.");}
                  catch(DirectoryNotFoundException){result.AppendLine("No log has been written yet.");}
                  catch(IOException error){result.AppendLine("Could not read this log: "+error.Message);}
                  catch(UnauthorizedAccessException error){result.AppendLine("Could not read this log: "+error.Message);}
                result.AppendLine();
            }
            return result.ToString();
        }
        public static void Save(Preferences p) {
            Directory.CreateDirectory(Data);
            string temp = PreferencesFile + ".tmp";
            File.WriteAllText(temp,Json.Serialize(p),new UTF8Encoding(false));
            if (File.Exists(PreferencesFile)) File.Replace(temp,PreferencesFile,null);
            else File.Move(temp,PreferencesFile);
            using (var key = Registry.CurrentUser.CreateSubKey(ProductKey)) {
                key.SetValue("GraphicsAdapter",p.GraphicsAdapter,RegistryValueKind.String);
                key.SetValue("UseGpu",p.Gpu ? 1 : 0,RegistryValueKind.DWord);
                key.SetValue("VoiceVariation",p.VoiceVariation,RegistryValueKind.DWord);
                key.SetValue("VolumeBoost",p.VolumeBoost ? 1 : 0,RegistryValueKind.DWord);
                key.SetValue("TrebleGain",p.TrebleGain,RegistryValueKind.DWord);
                key.SetValue("PauseLength",p.PauseLength,RegistryValueKind.DWord);
                key.SetValue("SmoothSayAll",p.SmoothSayAll ? 1 : 0,RegistryValueKind.DWord);
                key.SetValue("ReadingFallback",p.ReadingFallback ?? "",RegistryValueKind.String);
            }
        }
        public static List<Voice> Voices(string folder) {
            var voices = Json.Deserialize<List<Voice>>(File.ReadAllText(Path.Combine(folder,"voices.json")));
            if (voices == null || voices.Count == 0)
                throw new InvalidDataException("The voice catalogue is incomplete.");
            var ids=new HashSet<string>(StringComparer.Ordinal);
            var stock=new HashSet<string>(Directory.EnumerateFiles(Path.Combine(folder,"model","voices"),"*.safetensors")
                .Select(Path.GetFileNameWithoutExtension),StringComparer.OrdinalIgnoreCase);
            stock.Remove("default"); // The engine fallback is not a selectable voice.
            foreach (var v in voices) {
                if (v==null || !System.Text.RegularExpressions.Regex.IsMatch(v.id ?? "", @"^PhononSAPI_0[0-7]_[a-z0-9]+_[0-9a-f]{16}$") ||
                    !System.Text.RegularExpressions.Regex.IsMatch(v.legacyId ?? "", @"^PhononSAPI_[0-9a-f]{16}$") ||
                    String.IsNullOrWhiteSpace(v.name) || v.name.IndexOfAny(new[] {'/','\\','\0'}) >= 0 ||
                    !new[] {"en","de","es","fr","pt"}.Contains(v.language) || !ids.Add(v.id) || !stock.Remove(v.name))
                    throw new InvalidDataException("Invalid voice catalogue.");
            }
            if(stock.Count!=0)throw new InvalidDataException("The voice catalogue is incomplete.");
            return voices;
        }
        public static string LanguageName(string locale) {
            if(InterfaceText.Language!=null && InterfaceText.Language!="en")return InterfaceText.DisplayLanguage(locale);
            switch(locale) {
                case "en-GB":return "English UK";case "en-US":return "English US";case "en":return "English Character Voices";
                case "fr-FR":return "French";case "de-DE":return "German";case "pt-BR":return "Portuguese Brazil";
                case "es-ES":return "Spanish Spain";case "es-MX":return "Spanish Mexico";
                default:
                    return LanguagePack.All.Any(pack=>pack.Locale==locale)?CultureInfo.GetCultureInfo(locale).Parent.DisplayName:locale;
            }
        }
        [STAThread] public static int Main(string[] args) {
            if(args.Length==1 && args[0]==RestartUpdate.ApplyOption) {
                try{return RestartUpdate.Apply();}catch{return 1;}
            }
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            try {
                if (args.Length == 1 && args[0] == "--check-package") { Installer.Validate(Folder); return 0; }
                if(args.Length==4 && args[0]==CooperativeUpdate.Option)return CooperativeUpdate.Run(args);
                if(args.Length==2 && args[0]==RestartUpdate.QueueOption){RestartUpdate.Queue(args[1]);return 0;}
                if(args.Length==1 && args[0]==RestartUpdate.CancelOption){RestartUpdate.Cancel();return 0;}
                if(args.Length==2 && args[0]==ImportedVoices.OpenFileOption){
                    InterfaceText.Select(LoadPreferences().AppLanguage);
                    string locale;
                    ImportVoiceDialog.ImportFile(new ImportedVoices(Data,Folder),args[1],null,out locale);
                    return 0;
                }
                if (args.Length != 0) throw new ArgumentException("Unknown command line option.");
                Application.Run(new MainForm()); return 0;
            } catch (Exception error) {
                Log(error.ToString());
                if (args.Contains("--check-package")) return 1;
                MessageBox.Show(error.Message,"Phonon SAPI",MessageBoxButtons.OK,MessageBoxIcon.Error); return 1;
            }
        }
    }

    internal sealed class GraphicsChoice {
        internal readonly string Id, Name;
        internal GraphicsChoice(string id,string name) {Id=id;Name=name;}
        public override string ToString() {return Name;}
        internal static bool ValidId(string id) {
            return id!=null && id.Length==32 && id.All(ch=>(ch>='0' && ch<='9') || (ch>='a' && ch<='f'));
        }
        internal static GraphicsChoice[] Parse(string text) {
            var choices=new Dictionary<string,GraphicsChoice>(StringComparer.Ordinal);
            foreach(string row in text.Split('\n').Take(64)) {
                int tab=row.IndexOf('\t');
                if(tab!=32 || row.Length>289)continue;
                var id=row.Substring(0,tab);var name=row.Substring(tab+1).Trim();
                if(ValidId(id) && name.Length>0 && !name.Any(Char.IsControl) && !choices.ContainsKey(id))
                    choices.Add(id,new GraphicsChoice(id,name));
            }
            return choices.Values.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(x=>x.Id,StringComparer.Ordinal).ToArray();
        }
        internal static GraphicsChoice[] Discover() {
            try {
                using(var helper=Process.Start(new ProcessStartInfo(Path.Combine(App.Folder,"PhononHost.exe"),"--graphics-adapters"){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8
                })) {
                    var output=helper.StandardOutput.ReadToEndAsync();
                    if(!helper.WaitForExit(5000)) {
                        try {helper.Kill();}catch(InvalidOperationException){}
                        helper.WaitForExit(1000);
                        return new GraphicsChoice[0];
                    }
                    if(helper.ExitCode==0 && output.Wait(1000))return Parse(output.Result);
                }
            } catch(Exception error){App.Log("Could not list graphics adapters: "+error.Message);}
            return new GraphicsChoice[0];
        }
    }

    internal static class BackendStatus {
        const string GpuRetrySetting="GpuRetryGeneration";
        const uint QueryLimitedInformation=0x1000;
        const ushort MachineUnknown=0, MachineX64=0x8664, MachineArm64=0xaa64;
        const int Starting=1,Vulkan=2,Cpu=3,CpuFallback=4,Failed=5;

        [DllImport("kernel32.dll")] static extern SafeProcessHandle OpenProcess(uint access,bool inherit,int id);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(SafeProcessHandle process,uint flags,StringBuilder path,ref int length);
        [DllImport("kernel32.dll",ExactSpelling=true)]
        static extern bool IsWow64Process2(SafeProcessHandle process,out ushort image,out ushort native);

        internal static void RequestGpuRetry() {
            using(var key=Registry.CurrentUser.CreateSubKey(App.ProductKey)) {
                object current=key.GetValue(GpuRetrySetting);
                int next=current is int?unchecked((int)current+1):1;
                key.SetValue(GpuRetrySetting,next,RegistryValueKind.DWord);
            }
        }

        internal static string CpuLabel(ushort image,ushort native) {
            if(native==MachineArm64) {
                if(image==MachineArm64)return "CPU (native ARM64)";
                if(image==MachineX64)return "CPU (x64 emulated on ARM)";
            } else if(native==MachineX64 && image==MachineX64)return "CPU (native x64)";
            return null;
        }
        internal static bool HasCpuOnlyArmHelper(string folder) {
            try {return ExecutableMachine(Path.Combine(folder,"PhononHost.exe"))==MachineArm64;}
            catch(IOException){return false;}
            catch(UnauthorizedAccessException){return false;}
        }
        internal static ushort ExecutableMachine(string path) {
            const ushort DosSignature=0x5a4d;
            const uint PeSignature=0x00004550;
            const int PePointerOffset=0x3c;
            using(var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
            using(var header=new BinaryReader(file)) {
                if(file.Length<PePointerOffset+sizeof(int) || header.ReadUInt16()!=DosSignature)return MachineUnknown;
                file.Position=PePointerOffset;
                int offset=header.ReadInt32();
                if(offset<PePointerOffset+sizeof(int) || offset>file.Length-sizeof(uint)-sizeof(ushort))return MachineUnknown;
                file.Position=offset;
                return header.ReadUInt32()==PeSignature?header.ReadUInt16():MachineUnknown;
            }
        }
        static string CpuLabelForProcess(SafeProcessHandle process,string executable) {
            try {
                ushort image,native;
                if(!IsWow64Process2(process,out image,out native))return null;
                // An emulated x64 process on ARM can report the same image value as a native process.
                if(image==MachineUnknown)image=ExecutableMachine(executable);
                return CpuLabel(image,native);
            } catch(EntryPointNotFoundException){return null;}
              catch(IOException){return null;}
              catch(UnauthorizedAccessException){return null;}
        }
        internal static string Describe(IList<Tuple<int,string>> reports,bool requestedGpu,bool unknownActive) {
            var names=reports.OrderBy(r=>r.Item1).Select(r=>{
                switch(r.Item1) {
                    case Starting:return "Initializing";
                    case Vulkan:return "GPU (Vulkan)";
                    case Cpu:return r.Item2??"CPU (GPU disabled)";
                    case CpuFallback:return r.Item2==null?"CPU fallback (GPU initialization unavailable)":r.Item2+" (GPU initialization unavailable)";
                    case Failed:return "Initialization failed";
                    default:return "Unknown backend";
                }
            }).Distinct().ToArray();
            string text=names.Length==0?(unknownActive?"Current engine has not reported its backend.":"Not initialized."):String.Join("; ",names)+".";
            if(names.Length>0 && unknownActive)text+=" Another engine has not reported its backend.";
            if(reports.Any(r=>requestedGpu?r.Item1==Cpu:r.Item1==Vulkan || r.Item1==CpuFallback))text+=" GPU preference changes apply on the next utterance.";
            return text;
        }
        internal static string Current(bool requestedGpu,out bool cpuFallback) {
            var reports=new List<Tuple<int,string>>();var adapters=new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);bool unknown=false;
            foreach(var process in Process.GetProcessesByName("PhononHost").Take(64))using(process) {
                try { using(var handle=OpenProcess(QueryLimitedInformation,false,process.Id)) {
                    if(handle.IsInvalid)continue;
                    var path=new StringBuilder(32768);
                    int length=path.Capacity;
                    if(!QueryFullProcessImageName(handle,0,path,ref length))continue;
                    string executable=path.ToString();
                    string folder=Path.GetDirectoryName(executable);
                    if(!String.Equals(folder,App.Folder,StringComparison.OrdinalIgnoreCase) && !String.Equals(folder,App.InstallRoot,StringComparison.OrdinalIgnoreCase))continue;
                    try {
                        using(var mapping=MemoryMappedFile.OpenExisting("Local\\PhononSAPI.Backend."+process.Id,MemoryMappedFileRights.Read))
                        using(var view=mapping.CreateViewAccessor(0,24,MemoryMappedFileAccess.Read)) {
                            uint version=view.ReadUInt32(4);
                            if(view.ReadUInt32(0)!=0x42534850 || (version!=1 && version!=2) ||
                               view.ReadUInt64(8)!=(ulong)process.StartTime.ToUniversalTime().ToFileTimeUtc() || view.ReadUInt32(20)!=0){unknown=true;continue;}
                            int state=view.ReadInt32(16);if(state<Starting || state>Failed){unknown=true;continue;}
                            reports.Add(Tuple.Create(state,state==Cpu || state==CpuFallback?CpuLabelForProcess(handle,executable):null));
                            if(version==2 && state==Vulkan)using(var nameView=mapping.CreateViewAccessor(24,256,MemoryMappedFileAccess.Read)) {
                                var name=new StringBuilder();
                                for(int index=0;index<128;index++){
                                    char ch=(char)nameView.ReadUInt16(index*2);
                                    if(ch=='\0')break;
                                    if(!Char.IsControl(ch))name.Append(ch);
                                }
                                if(name.Length>0)adapters.Add(name.ToString());
                            }
                        }
                    }catch(FileNotFoundException){unknown=true;}
                }}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(UnauthorizedAccessException){unknown=true;}catch(IOException){unknown=true;}
            }
            cpuFallback=reports.Any(r=>r.Item1==CpuFallback);
            string status=Describe(reports,requestedGpu,unknown);
            return adapters.Count==0?status:status.Replace("GPU (Vulkan)","GPU (Vulkan): "+String.Join(", ",adapters));
        }
    }

    internal static class SapiTraceSettings {
        const string RegistryValue="SapiTraceUntil";
        internal const int DurationMinutes=2;
        internal static bool IsActive(long until,DateTime now) {
            long ticks=now.ToFileTimeUtc();
            return until>ticks && until-ticks<=TimeSpan.FromMinutes(DurationMinutes).Ticks;
        }
        internal static bool Active() {
            try {
                using(var key=Registry.CurrentUser.OpenSubKey(App.ProductKey)) {
                    object until=key==null?null:key.GetValue(RegistryValue);
                    return until is long && IsActive((long)until,DateTime.UtcNow);
                }
            } catch(UnauthorizedAccessException){return false;}
              catch(System.Security.SecurityException){return false;}
        }
        internal static void Set(string folder,bool enabled) {
            using(var key=Registry.CurrentUser.CreateSubKey(App.ProductKey)) {
                key.DeleteValue(RegistryValue,false);
                if(!enabled)return;
                Directory.CreateDirectory(folder);
                if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("The diagnostics folder is redirected.");
                string path=Path.Combine(folder,"sapi-trace.log");
                if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("The trace file is redirected.");
                using(new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.Read)) {}
                key.SetValue(RegistryValue,DateTime.UtcNow.AddMinutes(DurationMinutes).ToFileTimeUtc(),RegistryValueKind.QWord);
            }
        }
    }

    internal sealed class DiagnosticsDialog : Form {
        readonly string folder;
        readonly TextBox details=new TextBox {ReadOnly=true,Multiline=true,WordWrap=false,ScrollBars=ScrollBars.Both,Dock=DockStyle.Fill,AccessibleName="Recent diagnostic logs"};
        readonly Button trace=new Button {AutoSize=true};
        readonly System.Windows.Forms.Timer traceTimer=new System.Windows.Forms.Timer {Interval=1000};
        public DiagnosticsDialog(string path) {
            folder=path;Text="Phonon SAPI diagnostics";Size=new Size(850,550);MinimumSize=new Size(500,350);
            var layout=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Padding=new Padding(10)};
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(details,0,0);
            var buttons=new FlowLayoutPanel {AutoSize=true,Dock=DockStyle.Fill};
            var refresh=new Button {Text="&Refresh"};var copy=new Button {Text="&Copy"};var close=new Button {Text="C&lose",DialogResult=DialogResult.Cancel};
            buttons.Controls.AddRange(new Control[]{trace,refresh,copy,close});layout.Controls.Add(buttons,0,1);Controls.Add(layout);CancelButton=close;
            refresh.Click+=(s,e)=>RefreshLog();copy.Click+=(s,e)=>{try{Clipboard.SetText(details.Text);}catch(ExternalException){MessageBox.Show(this,"The clipboard is busy. Please try again.",Text);}};
            trace.Click+=(s,e)=>ToggleTrace();
            traceTimer.Tick+=(s,e)=>UpdateTraceButton();
            UpdateTraceButton();traceTimer.Start();
            close.Click+=(s,e)=>Close();Shown+=(s,e)=>{details.Focus();details.Select(0,0);};RefreshLog();
        }
        void UpdateTraceButton() {
            string label=SapiTraceSettings.Active()?"Stop SAPI &trace":"Start SAPI &trace";
            if(trace.Text!=label)trace.Text=label;
        }
        void ToggleTrace() {
            try {
                bool start=!SapiTraceSettings.Active();
                SapiTraceSettings.Set(folder,start);
                UpdateTraceButton();RefreshLog();
                if(start)MessageBox.Show(this,"The SAPI trace runs for two minutes. It records request boundaries, fragment action codes and lengths, but no spoken text or audio. Reproduce the issue, then return here to stop the trace and refresh the log.",Text,
                    MessageBoxButtons.OK,MessageBoxIcon.Information);
            } catch(IOException error){MessageBox.Show(this,error.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
              catch(UnauthorizedAccessException error){MessageBox.Show(this,error.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
              catch(System.Security.SecurityException error){MessageBox.Show(this,error.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
        protected override void Dispose(bool disposing) {
            if(disposing)traceTimer.Dispose();
            base.Dispose(disposing);
        }
        void RefreshLog() {
            string text=App.ReadDiagnostics(folder);if(details.Text==text)return;
            int start=details.SelectionStart,length=details.SelectionLength;details.Text=text;
            details.Select(Math.Min(start,text.Length),Math.Min(length,Math.Max(0,text.Length-start)));
        }
    }

    public static class Installer {
        public static string Hash(Stream stream) { using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
        public static void Validate(string root) {
            RejectLinks(root);
            var hashes=App.Json.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(root,"files.json")));
            if(hashes == null || hashes.Count < 110 || hashes.Count > 180) throw new InvalidDataException("Invalid package inventory.");
            string canonical=Path.GetFullPath(root).TrimEnd('\\')+"\\";
            foreach(var entry in hashes) {
                string path=SafePath(canonical,entry.Key);
                if(!File.Exists(path) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new InvalidDataException("Missing or unsafe package file.");
                using(var file=File.OpenRead(path)) if(Hash(file)!=entry.Value) throw new InvalidDataException("A package file is damaged: "+entry.Key);
            }
            var actual=Directory.GetFiles(root,"*",SearchOption.AllDirectories).Select(p=>p.Substring(canonical.Length).Replace('\\','/')).Where(p=>p!="files.json").OrderBy(p=>p,StringComparer.Ordinal).ToArray();
            if(!actual.SequenceEqual(hashes.Keys.OrderBy(p=>p,StringComparer.Ordinal))) throw new InvalidDataException("The package contains unexpected files.");
            foreach(string required in new[]{"PhononSAPI.exe","PhononSAPI.exe.config","PhononHost.exe","PhononSAPI32.dll","PhononSAPI64.dll","voices.json","runtime/ptts_ffi.dll","runtime/libunwind.dll","model/config.json","model/tokenizer.json","model/model.safetensors"})
                if(!hashes.ContainsKey(required)) throw new InvalidDataException("Required package asset missing: "+required);
            foreach(var voice in App.Voices(root)) if(!hashes.ContainsKey("model/voices/"+voice.name+".safetensors")) throw new InvalidDataException("Voice data missing.");
        }
        static void RejectLinks(string folder) {
            if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0) throw new InvalidDataException("A package directory is redirected.");
            foreach(var child in Directory.GetDirectories(folder)) RejectLinks(child);
        }
        public static string SafePath(string root,string relative) {
            if(String.IsNullOrEmpty(relative) || relative.Contains('\\') || relative.Contains(':') || relative.StartsWith("/") || relative.Split('/').Any(x=>x==".." || x=="." || x.Length==0))
                throw new InvalidDataException("Unsafe package path.");
            string path=Path.GetFullPath(Path.Combine(root,relative.Replace('/','\\')));
            if(!path.StartsWith(Path.GetFullPath(root).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Package path escapes its folder.");
            return path;
        }
    }

    public sealed class UpdateInfo {
        public string product; public string version; public string url; public string sha256;
        public string architecture;
        public long size; public string changes;
        internal string SignedManifest;
    }
    public sealed class Envelope { public string payload; public string signature; }
    public static class Updater {
        public const string Repo="OnjLouis/phononSAPI";
        // Verification only. Signing material is never distributed with this app.
        public const string Modulus="wcBm9EMsIbzawOOLc0a9HXZKVuGymcWePJlV2g611J7QiAc5PuZCebgmttAg+Iq2PI/+BX1bBRmnFeG89OLOmPosKxsrjYqpO2PtNoSTsAo+TPwlaNXntrrWDrnJNYdlugeypanNfTuAgir9yEE3WtKyENl5xZPQvwYweP1utOaUes95C0bxYNijumc+4dsRfxXRqxF5+TJw7QhX4MRC3Yid4TISyIz+M9rfVxJiVVQvDdbanoJ1m3qr7SKzXpHuLe0ZsKOnJ0fSYbFU78d0VZv7t748RzGuCYlleqQ4VVxTrVtF/0pszkwWmLhANY4hDOs3laWXOr4PLBlG2TgeKqomDocW9ko62jYA6LrFUdjjnEmm1KJeJKFshSlwCzcwD7lDiy0jV75ncRyzfGOxTYZ+xwd6Siys8p1EsfWot2BgjJTdocOV219ucD6tqfyudZ9olioHrZHSd95XV6u1ZNBOF+57ko0p5nTRXGWswznSl5VTUP+jxadMWLObLhBt";
        public static UpdateInfo Verify(string json) {
            return VerifyWithKey(json,new RSAParameters {Modulus=Convert.FromBase64String(Modulus),Exponent=new byte[]{1,0,1}});
        }
        internal static UpdateInfo VerifyWithKey(string json,RSAParameters verificationKey) {
            if(json.Length>128*1024) throw new InvalidDataException("Update information is too large.");
            Envelope envelope=App.Json.Deserialize<Envelope>(json);
            byte[] payload=Convert.FromBase64String(envelope.payload), signature=Convert.FromBase64String(envelope.signature);
            using(var rsa=new RSACryptoServiceProvider()) {
                rsa.PersistKeyInCsp=false;
                rsa.ImportParameters(verificationKey);
                if(!rsa.VerifyData(payload,CryptoConfig.MapNameToOID("SHA256"),signature)) throw new CryptographicException("The update signature is invalid.");
            }
            var info=App.Json.Deserialize<UpdateInfo>(new UTF8Encoding(false,true).GetString(payload));
            ValidateInfo(info);
            info.SignedManifest=json;
            return info;
        }
        static void ValidateInfo(UpdateInfo info) {
            if(info==null) throw new InvalidDataException("Missing update metadata.");
            if(info.product!="phononSapi" || !System.Text.RegularExpressions.Regex.IsMatch(info.version??"",@"^\d+\.\d+\.\d+$") ||
                (info.architecture!=null && info.architecture!="x64" && info.architecture!="arm64") ||
                info.url!="https://github.com/"+Repo+"/releases/download/v"+info.version+"/Phonon-SAPI-"+info.version+
                    (info.architecture=="arm64"?"-ARM64":"")+".msi" ||
                info.size<=0 || info.size>256L*1024*1024 || !System.Text.RegularExpressions.Regex.IsMatch(info.sha256??"",@"^[0-9a-f]{64}$"))
                throw new InvalidDataException("Signed update metadata does not match Phonon SAPI.");
        }
        internal static string ManifestAsset(bool nativeArm) {
            return nativeArm?"phononSapi-arm64-update.json":"phononSapi-update.json";
        }
        internal static void RequireArchitecture(UpdateInfo info,bool nativeArm) {
            if((info.architecture??"x64")!=(nativeArm?"arm64":"x64"))
                throw new InvalidDataException("The signed update is for a different Phonon SAPI architecture.");
        }
        internal static void RequireInstalledArchitecture(UpdateInfo info) {
            string helper=Path.Combine(App.InstallRoot,"PhononHost.exe");
            ushort image=BackendStatus.ExecutableMachine(helper);
            if(image!=0xaa64 && image!=0x8664)
                throw new InvalidDataException("The installed Phonon SAPI architecture could not be verified.");
            RequireArchitecture(info,image==0xaa64);
        }
        public static HttpClient Client() {
            var client=new HttpClient {Timeout=TimeSpan.FromMinutes(10),MaxResponseContentBufferSize=128*1024};
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PhononSAPI/"+App.Version); return client;
        }
        public static async Task<UpdateInfo> Check() {
            bool nativeArm=BackendStatus.HasCpuOnlyArmHelper(App.InstallRoot);
            using(var client=Client()) {
                string json=await client.GetStringAsync("https://api.github.com/repos/"+Repo+"/releases/latest");
                var release=App.Json.Deserialize<Dictionary<string,object>>(json);
                string tag=Convert.ToString(release["tag_name"],CultureInfo.InvariantCulture);
                if(!System.Text.RegularExpressions.Regex.IsMatch(tag,@"^v\d+\.\d+\.\d+$")) throw new InvalidDataException("Invalid release version.");
                if(new Version(tag.Substring(1))<=new Version(App.Version))return null;
                string manifest=await client.GetStringAsync("https://github.com/"+Repo+"/releases/download/"+tag+"/"+ManifestAsset(nativeArm));
                var info=Verify(manifest);
                if("v"+info.version!=tag) throw new InvalidDataException("Release version mismatch.");
                RequireInstalledArchitecture(info);
                return info;
            }
        }
        public static async Task<string> Download(UpdateInfo info,CancellationToken cancellation) {
            RequireInstalledArchitecture(info);
            using(var client=Client()) return await DownloadWithClient(info,cancellation,client);
        }
        internal static async Task<string> DownloadWithClient(UpdateInfo info,CancellationToken cancellation,HttpClient client) {
            ValidateInfo(info);
            string stage=Path.Combine(App.Data,"updates",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try {
                string archive=Path.Combine(stage,"Phonon-SAPI-"+info.version+".msi");
                using(var response=await client.GetAsync(info.url,HttpCompletionOption.ResponseHeadersRead,cancellation)) {
                    response.EnsureSuccessStatusCode();
                    using(var input=await response.Content.ReadAsStreamAsync()) using(var output=new FileStream(archive,FileMode.CreateNew,FileAccess.Write)) {
                        byte[] block=new byte[65536]; long total=0; int count;
                        while((count=await input.ReadAsync(block,0,block.Length,cancellation))>0) {
                            total+=count; if(total>info.size) throw new InvalidDataException("Update exceeds signed size.");
                            await output.WriteAsync(block,0,count,cancellation);
                        }
                        if(total!=info.size) throw new InvalidDataException("Incomplete update download.");
                    }
                }
                using(var file=File.OpenRead(archive)) if(Installer.Hash(file)!=info.sha256) throw new CryptographicException("Update hash mismatch.");
                WindowsInstaller.Validate(archive,info.version);
                return archive;
            } catch { Directory.Delete(stage,true); throw; }
        }
        internal static void CleanOldDownloads(string root,DateTime now) {
            try {
                for(string path=Path.GetFullPath(root);path!=null;path=Path.GetDirectoryName(path)) {
                    if(!Directory.Exists(path))return;
                    if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return;
                }
                foreach(string folder in Directory.EnumerateDirectories(root).Take(64)) {
                    try {
                        if(!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(folder),@"^[0-9a-f]{32}$") ||
                           (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)continue;
                        var entries=Directory.EnumerateFileSystemEntries(folder).Take(4).ToArray();
                        if(entries.Length==0 || entries.Length>3)continue;
                        bool hasRunner=entries.Any(file=>Path.GetFileName(file)==CooperativeUpdate.Runner);
                        if(!hasRunner && entries.Length!=1)continue;
                        if(entries.Any(file=>{
                            string name=Path.GetFileName(file);
                            bool known=System.Text.RegularExpressions.Regex.IsMatch(name,@"^Phonon-SAPI-\d+\.\d+\.\d+\.msi$") ||
                                (hasRunner && (name==CooperativeUpdate.Runner || name=="phononSapi-update.json"));
                            return !known || (File.GetAttributes(file)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0 ||
                                now-File.GetLastWriteTimeUtc(file)<TimeSpan.FromHours(24);
                        }))continue;
                        // Check all locks before removing anything, including an executing helper.
                        foreach(string file in entries)using(File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None)){}
                        foreach(string file in entries)File.Delete(file);
                        Directory.Delete(folder,false);
                    }catch(IOException){}catch(UnauthorizedAccessException){}
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }

    internal sealed class PreviewSample {
        public string Text { get; private set; }
        public bool IsCustom { get; private set; }
        public PreviewSample() { Reset("en-GB"); }
        public void Edit(string text) { Text=text; IsCustom=true; }
        public void Follow(string locale) { if(!IsCustom)Reset(locale); }
        public void Reset(string locale) {
            switch((locale??"").Split('-')[0].ToLowerInvariant()) {
                case "de": Text="Guten Tag! So klingt Phonon auf Deutsch."; break;
                case "es": Text="\u00a1Hola! As\u00ed suena Phonon en espa\u00f1ol."; break;
                case "fr": Text="Bonjour ! Voici un aper\u00e7u de Phonon en fran\u00e7ais."; break;
                case "pt": Text="Ol\u00e1! Este \u00e9 um exemplo da voz do Phonon em portugu\u00eas."; break;
                case "ar": Text="\u0645\u0631\u062d\u0628\u064b\u0627! \u0647\u0630\u0627 \u0645\u062b\u0627\u0644 \u0639\u0644\u0649 \u0635\u0648\u062a \u0641\u0648\u0646\u0648\u0646 \u0628\u0627\u0644\u0639\u0631\u0628\u064a\u0629."; break;
                case "fi": Text="Hei! T\u00e4lt\u00e4 Phonon kuulostaa suomeksi."; break;
                case "hi": Text="\u0928\u092e\u0938\u094d\u0924\u0947! \u092f\u0939 \u0939\u093f\u0902\u0926\u0940 \u092e\u0947\u0902 \u092b\u094b\u0928\u0949\u0928 \u0915\u0940 \u0906\u0935\u093e\u091c\u093c \u0939\u0948\u0964"; break;
                case "it": Text="Ciao! Ecco come suona Phonon in italiano."; break;
                case "ja": Text="\u3053\u3093\u306b\u3061\u306f\u3002\u3053\u308c\u306f\u65e5\u672c\u8a9e\u306e\u97f3\u58f0\u30b5\u30f3\u30d7\u30eb\u3067\u3059\u3002"; break;
                case "ko": Text="\uc548\ub155\ud558\uc138\uc694. \ud55c\uad6d\uc5b4 \uc74c\uc131 \uc608\uc81c\uc785\ub2c8\ub2e4."; break;
                case "nb": case "no": Text="Hei! Slik h\u00f8res Phonon ut p\u00e5 norsk bokm\u00e5l."; break;
                case "nl": Text="Hallo! Zo klinkt Phonon in het Nederlands."; break;
                case "pl": Text="Dzie\u0144 dobry! Tak brzmi Phonon po polsku."; break;
                case "sv": Text="Hej! S\u00e5 h\u00e4r l\u00e5ter Phonon p\u00e5 svenska."; break;
                default: Text="Hello! This is how Phonon sounds in English."; break;
            }
            IsCustom=false;
        }
    }

    public sealed class MainForm : Form {
        readonly Preferences preferences=App.LoadPreferences();
        readonly List<Voice> catalogue=App.Voices(App.Folder);
        readonly ImportedVoices imports=new ImportedVoices(App.Data,App.Folder);
        readonly ComboBox languages=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
        readonly ListBox voices=new ListBox();
        readonly Button previousLanguage=new Button {Text="Previous language",AutoSize=true};
        readonly Button nextLanguage=new Button {Text="Next language",AutoSize=true};
        readonly Button previousVoice=new Button {Text="Previous voice",AutoSize=true};
        readonly Button nextVoice=new Button {Text="Next voice",AutoSize=true};
        readonly TextBox text=new TextBox {Multiline=true,ScrollBars=ScrollBars.Vertical};
        readonly PreviewSample preview=new PreviewSample();
        readonly Button resetSample=new PreviewButton("Reset Sample","Ctrl+R");
        readonly Button manageVoices=new Button {Text="&Manage Imported Voices...",AutoSize=true};
        readonly Button manageLanguages=new Button {Text="Manage Language Pac&ks...",AutoSize=true};
        readonly Button readingFallback=new Button {Text="Ad&just reading fallback...",AutoSize=true};
        readonly LanguagePackStore packStore=LanguagePackStore.ForCurrentUser();
        readonly LanguagePackBatch packBatch;
        LanguagePack[] installedPacks=new LanguagePack[0];
        List<Voice> availableVoices=new List<Voice>();
        bool waitingForPackCancellation;
        bool synchronizingPreview;
        bool refreshingVoices, voiceChangesEnabled;
        readonly CheckBox playOnVoiceChange=new CheckBox {Text="Pla&y when voice changes",AutoSize=true};
        readonly NumericUpDown rate=new NumericUpDown {Minimum=0,Maximum=100,Increment=5};
        readonly NumericUpDown pitch=new NumericUpDown {Minimum=0,Maximum=100,Increment=5};
        readonly NumericUpDown volume=new NumericUpDown {Minimum=0,Maximum=100,Value=100};
        readonly CheckBox volumeBoost=new CheckBox {Text="Volume boost",AutoSize=true};
        readonly ComboBox treble=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
        readonly ComboBox pauseLength=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
        readonly CheckBox smoothSayAll=new CheckBox {Text="Smooth Say All",AutoSize=true};
        readonly ComboBox voiceVariation=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
        readonly CheckBox gpu=new CheckBox {Text="Use &GPU acceleration",AutoSize=true};
        readonly ComboBox graphicsAdapter=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Enabled=false};
        readonly ComboBox interval=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
        readonly PackActivityLabel status=new PackActivityLabel {AutoSize=true,Text="Ready"};
        readonly TextBox backend=new TextBox {ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical};
        readonly Button retryGpu=new Button {Text="Retry GPU &now",AccessibleName="Retry GPU now",AutoSize=true,Enabled=false};
        int importedCount;
        DiagnosticsDialog diagnosticsWindow;
        readonly Button play=new PreviewButton("Play","Ctrl+T"), stop=new Button {Text="&Stop"}, check=new UpdateCheckButton();
        dynamic speech;
        bool checking;
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer {Interval=60000};
        readonly System.Windows.Forms.Timer backendTimer=new System.Windows.Forms.Timer {Interval=2000};
        readonly CancellationTokenSource closing=new CancellationTokenSource();
        public MainForm() {
            preferences.AppLanguage=InterfaceText.Select(preferences.AppLanguage);
            packBatch=new LanguagePackBatch(packStore);
            packBatch.DownloadReady+=pack=>{
                RefreshPacks();
                string message=InterfaceText.Format("{0} is ready.",App.LanguageName(pack.Locale));
                var dialog=ActiveForm as ManageLanguagesDialog;
                if(dialog!=null && dialog.Owner==this)dialog.AnnounceReady(message);
                else if(ActiveForm==this)status.Announce(message);
                else status.Text=message;
            };
            Updater.CleanOldDownloads(Path.Combine(App.Data,"updates"),DateTime.UtcNow);
            Text="Phonon SAPI "+App.Version; MinimumSize=new Size(540,380); Size=new Size(720,740);
            var viewport=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
            var layout=new TableLayoutPanel {Dock=DockStyle.Top,ColumnCount=2,Padding=new Padding(12),AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            viewport.Controls.Add(layout); Controls.Add(viewport);
            var saved=catalogue.FirstOrDefault(v=>v.legacyId==preferences.Voice);if(saved!=null)preferences.Voice=saved.id;
            installedPacks=LanguagePack.All.Where(packStore.Installed).ToArray();
            var appLanguage=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
            Add(layout,"App language:",appLanguage);
            InterfaceText.Languages(appLanguage,preferences.AppLanguage);
            Add(layout,"",previousLanguage);
            Add(layout,"&Language:",languages); RefreshLanguageChoices();
            Add(layout,"",nextLanguage);
            Add(layout,"",previousVoice);
            Add(layout,"&Voice:",voices); voices.Height=160;
            Add(layout,"",nextVoice);
            playOnVoiceChange.Checked=preferences.PlayOnVoiceChange;
            Add(layout,"",playOnVoiceChange);
            Add(layout,"",manageLanguages);
            Add(layout,"",manageVoices);
            Add(layout,"",readingFallback);
            Add(layout,"Te&xt:",text); text.Height=100;
            Add(layout,"&Rate:",rate); Add(layout,"Pi&tch:",pitch); Add(layout,"V&olume:",volume);
            volumeBoost.Checked=preferences.VolumeBoost;
            Add(layout,"",volumeBoost);
            Add(layout,"Treble gain (E&Q):",treble);
            treble.AccessibleName="Treble gain";
            treble.Items.AddRange(new object[]{"0 dB","+3 dB","+6 dB"});
            treble.SelectedIndex=preferences.TrebleGain/3;
            Add(layout,"Pa&use length:",pauseLength);
            pauseLength.Items.AddRange(new object[]{"Default","Shorter","Longer"});
            pauseLength.SelectedIndex=preferences.PauseLength;
            smoothSayAll.Checked=preferences.SmoothSayAll;
            Add(layout,"",smoothSayAll);
            Add(layout,"Voic&e variation:",voiceVariation);
            voiceVariation.Items.AddRange(new object[]{"Default","Less","More"});
            voiceVariation.SelectedIndex=preferences.VoiceVariation;
            rate.Value=preferences.Rate;
            pitch.Value=preferences.Pitch;
            volume.Value=Math.Max(0,Math.Min(100,preferences.Volume));
            gpu.Checked=preferences.Gpu;
            gpu.Enabled=!BackendStatus.HasCpuOnlyArmHelper(App.Folder);
            Add(layout,"",gpu);
            Add(layout,"Graphics ada&pter:",graphicsAdapter);
            graphicsAdapter.Items.Add(new GraphicsChoice("",InterfaceText.Get("Automatic")));
            if(preferences.GraphicsAdapter.Length>0)graphicsAdapter.Items.Add(new GraphicsChoice(preferences.GraphicsAdapter,"Saved adapter (unavailable)"));
            graphicsAdapter.SelectedIndex=graphicsAdapter.Items.Count-1;
            Add(layout,"Status (&backend and voices):",backend);
            backend.AccessibleName="Status";
            Action sizeBackend=()=>backend.Height=backend.Font.Height*3+6;
            backend.FontChanged+=(s,e)=>sizeBackend(); sizeBackend();
            Add(layout,"",retryGpu);
            retryGpu.Click+=(s,e)=>RetryGpu();
            var buttons=new FlowLayoutPanel {AutoSize=true,Dock=DockStyle.Fill};
            buttons.Controls.AddRange(new Control[]{play,stop,resetSample}); Add(layout,"",buttons);
            Add(layout,"Update &check:",interval); interval.Items.AddRange(new object[]{"Never","Hourly","Daily"});
            interval.SelectedIndex=preferences.Interval=="never"?0:preferences.Interval=="hourly"?1:2;
            Add(layout,"",check);
            var maintenance=new FlowLayoutPanel {AutoSize=true,Dock=DockStyle.Fill};
            var install=new Button {Text="Repair &installation",AutoSize=true}; var remove=new Button {Text="Remove &application",AutoSize=true}; var help=new Button {Text="&Help"};
            var diagnostics=new Button {Text="&Diagnostics",AutoSize=true};
            maintenance.Controls.AddRange(new Control[]{install,remove,help,diagnostics}); Add(layout,"",maintenance);
            var websites=new FlowLayoutPanel {AutoSize=true,Dock=DockStyle.Fill};
            var software=new Button {Text="Soft&ware catalogue",AutoSize=true,Tag=App.SoftwareUrl};
            var donate=new Button {Text="Donate",AutoSize=true,Tag=App.DonationUrl};
            var gradium=new Button {Text="Phonon &from Gradium",AutoSize=true};
            websites.Controls.AddRange(new Control[]{gradium,software,donate});Add(layout,"",websites);Add(layout,"",status);
            gradium.Click+=(s,e)=>OpenWebsite(App.GradiumUrl);
            software.Click+=(s,e)=>OpenWebsite(App.SoftwareUrl);donate.Click+=(s,e)=>OpenWebsite(App.DonationUrl);
            text.TextChanged+=(s,e)=>{if(!synchronizingPreview)preview.Edit(text.Text);};
            resetSample.Click+=(s,e)=>{Stop();preview.Reset(PreviewLocale());UpdatePreview();};
            languages.SelectedIndexChanged+=(s,e)=>{if(!refreshingVoices)RefreshVoices();}; RefreshVoices();
            previousLanguage.Click+=(s,e)=>StepLanguage(-1);nextLanguage.Click+=(s,e)=>StepLanguage(1);
            previousVoice.Click+=(s,e)=>StepVoice(-1);nextVoice.Click+=(s,e)=>StepVoice(1);
            gpu.CheckedChanged+=(s,e)=>{graphicsAdapter.Enabled=gpu.Checked && graphicsAdapter.Items.Count>1;Save();RefreshBackend();};
            interval.SelectedIndexChanged+=(s,e)=>Save();
            rate.ValueChanged+=(s,e)=>Save(); pitch.ValueChanged+=(s,e)=>Save(); volume.ValueChanged+=(s,e)=>Save();
            volumeBoost.CheckedChanged+=(s,e)=>Save();
            treble.SelectedIndexChanged+=(s,e)=>Save();
            pauseLength.SelectedIndexChanged+=(s,e)=>Save();
            smoothSayAll.CheckedChanged+=(s,e)=>Save();
            voiceVariation.SelectedIndexChanged+=(s,e)=>Save();
            graphicsAdapter.SelectionChangeCommitted+=(s,e)=>Save();
            voices.SelectedIndexChanged+=(s,e)=>{if(!refreshingVoices)VoiceChanged();};
            playOnVoiceChange.CheckedChanged+=(s,e)=>Save();
            voiceChangesEnabled=true;
            manageVoices.Click+=(s,e)=>ManageVoices();
            readingFallback.Click+=(s,e)=>ChooseReadingFallback();
            manageLanguages.Click+=(s,e)=>{
                ReleaseSpeech();
                using(var dialog=new ManageLanguagesDialog(packBatch))dialog.ShowDialog(this);
                RefreshPacks();manageLanguages.Focus();
            };
            play.Click+=(s,e)=>Play(); stop.Click+=(s,e)=>Stop();
            install.Click+=(s,e)=>Maintenance(false); remove.Click+=(s,e)=>Maintenance(true);
            help.Click+=(s,e)=>InterfaceText.Help(this);
            Action translate=()=>{
                changingInterface=true;
                try {
                    InterfaceText.Apply(this);
                    InterfaceText.Languages(appLanguage,preferences.AppLanguage);
                    InterfaceText.Choices(pauseLength,"Default","Shorter","Longer");
                    InterfaceText.Choices(voiceVariation,"Default","Less","More");
                    InterfaceText.Choices(interval,"Never","Hourly","Daily");
                    backend.AccessibleName=InterfaceText.Get("Status");
                    treble.AccessibleName=InterfaceText.Get("Treble gain");
                    RefreshLanguageChoices();
                    RefreshVoices();
                    RefreshStepButtons();
                    RefreshBackend();
                } finally { changingInterface=false; }
            };
            if(InterfaceText.Language!="en")translate();
            appLanguage.SelectionChangeCommitted+=(s,e)=>{
                var choice=InterfaceText.Codes[appLanguage.SelectedIndex];
                if(choice==preferences.AppLanguage)return;
                preferences.AppLanguage=InterfaceText.Select(choice);
                translate();
                Save();
                appLanguage.Focus();
            };
            diagnostics.Click+=(s,e)=>{if(diagnosticsWindow==null || diagnosticsWindow.IsDisposed)diagnosticsWindow=new DiagnosticsDialog(App.Data);diagnosticsWindow.Show(this);diagnosticsWindow.BringToFront();};
            check.Click+=async(s,e)=>await Check(true);
            timer.Tick+=async(s,e)=>await Check(false); Shown+=async(s,e)=>{timer.Start();backendTimer.Start();RefreshBackend();ShowStartupUpdateNotice();await Check(false);};
            backendTimer.Tick+=(s,e)=>{RefreshPacks();RefreshBackend();};
            Shown+=async(s,e)=>{
                var found=await Task.Run(()=>GraphicsChoice.Discover());
                if(IsDisposed || closing.IsCancellationRequested)return;
                graphicsAdapter.BeginUpdate();
                try {
                    string savedId=preferences.GraphicsAdapter;
                    if(graphicsAdapter.Items.Count>1)graphicsAdapter.Items.RemoveAt(1);
                    graphicsAdapter.Items.AddRange(found);
                    var savedAdapter=found.FirstOrDefault(item=>item.Id==savedId);
                    if(savedAdapter==null && savedId.Length>0) {
                        savedAdapter=new GraphicsChoice(savedId,"Saved adapter (unavailable)");
                        graphicsAdapter.Items.Add(savedAdapter);
                    }
                    graphicsAdapter.SelectedIndex=savedAdapter==null?0:graphicsAdapter.Items.IndexOf(savedAdapter);
                    graphicsAdapter.Enabled=gpu.Checked && graphicsAdapter.Items.Count>1;
                } finally {graphicsAdapter.EndUpdate();}
            };
            FormClosing+=ConfirmPackShutdown;
            FormClosing+=(s,e)=>{if(e.Cancel)return;closing.Cancel();timer.Stop();backendTimer.Stop();ReleaseSpeech();Save();if(diagnosticsWindow!=null)diagnosticsWindow.Close();};
            FormClosed+=(s,e)=>{timer.Dispose();backendTimer.Dispose();closing.Dispose();};
        }
        protected override void OnLoad(EventArgs e) {
            var work=Screen.FromControl(this).WorkingArea;
            Size=new Size(Math.Min(Width,work.Width),Math.Min(Height,work.Height));
            base.OnLoad(e);
        }
        void ShowStartupUpdateNotice() {
            string notice=RestartUpdate.Notice();
            if(notice.Length==0 || notice==preferences.LastStartupUpdateNotice)return;
            preferences.LastStartupUpdateNotice=notice;Save();
            MessageBox.Show(this,notice,"Phonon SAPI update",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
            return HandlePreviewShortcut(keyData,play.PerformClick,resetSample.PerformClick) ||
                HandleUpdateShortcut(keyData,check.PerformClick) || base.ProcessCmdKey(ref msg,keyData);
        }
        internal static bool HandlePreviewShortcut(Keys keyData,Action play,Action reset) {
            if(keyData==(Keys.Control|Keys.T)) {play();return true;}
            if(keyData==(Keys.Control|Keys.R)) {reset();return true;}
            return false;
        }
        internal static bool HandleUpdateShortcut(Keys keyData,Action checkNow) {
            if(keyData!=UpdateCheckButton.ShortcutKeys)return false;
            checkNow();
            return true;
        }
        internal static void Add(TableLayoutPanel panel,string label,Control control) {
            int row=panel.RowCount++; panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            if(label.Length>0) { var name=new Label {Text=label,AutoSize=true,MaximumSize=new Size(160,0),Anchor=AnchorStyles.Left,TabIndex=row*2}; panel.Controls.Add(name,0,row); control.AccessibleName=label.Replace("&","").TrimEnd(':'); }
            // Keep auto-sized rows from measuring a button at its stretched height.
            var button=control as Button;
            if(button!=null) SizeButton(button);
            if(control is FlowLayoutPanel)foreach(var action in control.Controls.OfType<Button>())SizeButton(action);
            control.TabIndex=row*2+1;
            control.Dock=DockStyle.Fill; control.Margin=new Padding(4,4,4,8); panel.Controls.Add(control,1,row);
        }
        static void SizeButton(Button button) {button.AutoSize=true;button.AutoSizeMode=AutoSizeMode.GrowAndShrink;}
        async void ConfirmPackShutdown(object sender,FormClosingEventArgs args) {
            if(!packBatch.Busy)return;
            if(args.CloseReason!=CloseReason.UserClosing){packBatch.Cancel();return;}
            args.Cancel=true;
            string message=packBatch.Removing?"Language removal is in progress. Cancel it and close Phonon SAPI?":
                "Language downloads are still running. Cancel them and close Phonon SAPI? Choose No to keep downloading.";
            if(waitingForPackCancellation || MessageBox.Show(this,message,
                Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            waitingForPackCancellation=true;
            packBatch.Cancel();await packBatch.Work;
            if(!IsDisposed)Close();
        }
        void RefreshLanguageChoices() {
            var current=languages.SelectedItem as LanguageChoice;
            var locales=catalogue.Select(v=>v.locale).Concat(installedPacks.Select(pack=>pack.Locale)).Distinct();
            refreshingVoices=true;languages.BeginUpdate();
            try {
                languages.Items.Clear();languages.Items.Add(new LanguageChoice());
                languages.Items.AddRange(locales.Select(locale=>new LanguageChoice{Locale=locale}).Cast<object>().ToArray());
                if(current!=null)languages.SelectedItem=languages.Items.Cast<LanguageChoice>().FirstOrDefault(choice=>choice.Locale==current.Locale);
                if(languages.SelectedIndex<0)languages.SelectedIndex=0;
            } finally {languages.EndUpdate();refreshingVoices=false;}
        }
        void RefreshPacks() {
            var updated=LanguagePack.All.Where(packStore.Installed).ToArray();
            if(updated.SequenceEqual(installedPacks))return;
            var voice=voices.SelectedItem as Voice;
            bool lost=voice!=null && installedPacks.Any(pack=>pack.Locale==voice.locale) &&
                !updated.Any(pack=>pack.Locale==voice.locale);
            if(lost)ReleaseSpeech();
            installedPacks=updated;RefreshLanguageChoices();
            var fallback=lost?catalogue.FirstOrDefault(v=>v.name=="Freya"):null;
            RefreshVoices(fallback==null?null:fallback.id);
        }
        void RefreshVoices(string preferred=null) {
            var selected=voices.SelectedItem as Voice;
            string name=preferred??(selected==null?preferences.Voice:selected.id);
            var available=new List<Voice>(catalogue);
            try {
                var imported=imports.List().ToArray();
                importedCount=imported.Length;
                var allowed=new HashSet<string>(imports.AvailableLocales());
                available.AddRange(imported.Where(voice=>allowed.Contains(voice.locale)));
            }
            catch(IOException error){App.Log(error.Message);}
            catch(UnauthorizedAccessException error){App.Log(error.Message);}
            available.AddRange(installedPacks.SelectMany(pack=>pack.Voices.OrderBy(voice=>voice).Select(voice=>new Voice {
                id="pack-"+pack.Code+"-"+voice,name=voice,locale=pack.Locale,language=pack.Code
            })));
            availableVoices=available;
            var reading=available.FirstOrDefault(v=>FallbackValue(v)==preferences.ReadingFallback);
            readingFallback.AccessibleName=InterfaceText.Format("Reading fallback: {0}",reading==null ?
                (String.IsNullOrEmpty(preferences.ReadingFallback)?InterfaceText.Get("None"):InterfaceText.Get("Unavailable")) : reading.ToString());
            if(name!=null && (name.StartsWith("pack-",StringComparison.Ordinal) || ImportedVoices.IsId(name)) &&
               !available.Any(v=>v.id==name)) {
                var fallback=available.FirstOrDefault(v=>v.name=="Freya");
                if(fallback!=null)name=fallback.id;
            }
            RefreshBackend();
            refreshingVoices=true;
            voices.BeginUpdate();
            try {
                voices.Items.Clear();
                var language=languages.SelectedItem as LanguageChoice;
                voices.Items.AddRange(available.Where(v=>language==null || language.Locale==null || v.locale==language.Locale).Cast<object>().ToArray());
                voices.SelectedItem=voices.Items.Cast<Voice>().FirstOrDefault(v=>v.id==name);
                if(voices.SelectedIndex<0 && voices.Items.Count>0) voices.SelectedIndex=0;
            } finally {
                voices.EndUpdate();
                refreshingVoices=false;
            }
            var current=voices.SelectedItem as Voice;
            if((current==null?null:current.id)!=(selected==null?null:selected.id)) VoiceChanged();
            else FollowPreview();
            RefreshStepButtons();
        }
        internal static string FallbackValue(Voice voice) {
            string locale=voice.locale=="en-GB"?"en-gb":voice.language;
            string name=ImportedVoices.IsId(voice.id)?voice.id:voice.name;
            return locale+"\n"+name;
        }
        void ChooseReadingFallback() {
            var choices=availableVoices.Where(v=>v.locale!="en").ToArray();
            var saved=choices.FirstOrDefault(v=>FallbackValue(v)==preferences.ReadingFallback);
            using(var dialog=new Form {Text=InterfaceText.Get("Reading fallback"),StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,
                ShowInTaskbar=false,ClientSize=new Size(445,145)}) {
                var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,Padding=new Padding(8)};
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                dialog.Controls.Add(layout);
                var language=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
                var voice=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
                var ok=new Button {Text="&OK",DialogResult=DialogResult.OK};
                var cancel=new Button {Text="&Cancel",DialogResult=DialogResult.Cancel};
                Add(layout,"&Language:",language);Add(layout,"&Voice:",voice);
                var commands=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoSize=true};
                commands.Controls.AddRange(new Control[]{ok,cancel});Add(layout,"",commands);
                dialog.AcceptButton=ok;dialog.CancelButton=cancel;
                Action refresh=()=>{
                    var selected=language.SelectedItem as LanguageChoice;
                    voice.Items.Clear();voice.Enabled=selected!=null && selected.Locale!=null;
                    if(voice.Enabled)voice.Items.AddRange(choices.Where(v=>v.locale==selected.Locale)
                        .OrderBy(v=>v.name,StringComparer.CurrentCultureIgnoreCase).Cast<object>().ToArray());
                    if(saved!=null && voice.Items.Contains(saved))voice.SelectedItem=saved;
                    ok.Enabled=!voice.Enabled || voice.SelectedItem!=null;
                };
                voice.SelectedIndexChanged+=(s,e)=>ok.Enabled=!voice.Enabled || voice.SelectedItem!=null;
                language.SelectedIndexChanged+=(s,e)=>refresh();
                language.Items.Add(InterfaceText.Get("None"));
                language.Items.AddRange(choices.Select(v=>v.locale).Distinct().OrderBy(App.LanguageName)
                    .Select(locale=>new LanguageChoice {Locale=locale}).Cast<object>().ToArray());
                language.SelectedIndex=saved==null?0:language.Items.IndexOf(language.Items.Cast<object>()
                    .OfType<LanguageChoice>().First(v=>v.Locale==saved.locale));
                InterfaceText.Apply(dialog);
                dialog.ActiveControl=language;
                if(dialog.ShowDialog(this)==DialogResult.OK) {
                    var selected=voice.SelectedItem as Voice;
                    var previous=preferences.ReadingFallback;
                    preferences.ReadingFallback=selected==null?"":FallbackValue(selected);
                    try {App.Save(preferences);RefreshVoices();}
                    catch(Exception error) {
                        preferences.ReadingFallback=previous;App.Log(error.Message);
                        MessageBox.Show(this,"Could not save the reading fallback.","Phonon SAPI",MessageBoxButtons.OK,MessageBoxIcon.Error);
                    }
                }
            }
            readingFallback.Focus();
        }
        void VoiceChanged() {
            FollowPreview();
            RefreshStepButtons();
            if(!voiceChangesEnabled)return;
            Save();
            if(playOnVoiceChange.Checked)Play();
        }
        internal static int AdjacentIndex(int count,int selected,int offset) {
            return count>1 && selected>=0 && selected<count?(selected+offset+count)%count:-1;
        }
        void StepLanguage(int offset) {
            int next=AdjacentIndex(languages.Items.Count,languages.SelectedIndex,offset);
            if(next>=0)languages.SelectedIndex=next;
        }
        void StepVoice(int offset) {
            int next=AdjacentIndex(voices.Items.Count,voices.SelectedIndex,offset);
            if(next>=0)voices.SelectedIndex=next;
        }
        void RefreshStepButtons() {
            int index=AdjacentIndex(languages.Items.Count,languages.SelectedIndex,-1);
            SetStep(previousLanguage,index<0?null:languages.Items[index].ToString());
            index=AdjacentIndex(languages.Items.Count,languages.SelectedIndex,1);
            SetStep(nextLanguage,index<0?null:languages.Items[index].ToString());
            index=AdjacentIndex(voices.Items.Count,voices.SelectedIndex,-1);
            SetStep(previousVoice,index<0?null:((Voice)voices.Items[index]).name);
            index=AdjacentIndex(voices.Items.Count,voices.SelectedIndex,1);
            SetStep(nextVoice,index<0?null:((Voice)voices.Items[index]).name);
        }
        internal static void SetStep(Button button,string destination) {
            string label=destination==null?button.Text:button.Text+": "+destination;
            if(button.AccessibleName!=label)button.AccessibleName=label;
            button.Enabled=destination!=null;
        }
        void ManageVoices() {
            Stop();
            var selected=voices.SelectedItem as Voice;
            using(var dialog=new ManageImportedVoicesDialog(imports,selected==null?null:selected.id)) {
                dialog.ShowDialog(this);
                if(dialog.Changed) {
                    var filter=languages.SelectedItem as LanguageChoice;
                    var changedLocale=dialog.LastAddedLocale??dialog.EditedLocale(selected==null?null:selected.id);
                    if(changedLocale!=null && filter!=null && filter.Locale!=null && filter.Locale!=changedLocale) {
                        refreshingVoices=true;
                        try {languages.SelectedIndex=0;}
                        finally {refreshingVoices=false;}
                    }
                    RefreshVoices(dialog.LastAdded);Save();
                }
            }
            manageVoices.Focus();
        }
        string PreviewLocale() {
            var voice=voices.SelectedItem as Voice;
            var language=languages.SelectedItem as LanguageChoice;
            return voice!=null?voice.locale:(language==null?null:language.Locale);
        }
        void FollowPreview() {preview.Follow(PreviewLocale());UpdatePreview();}
        void UpdatePreview() {
            if(text.Text==preview.Text)return;
            synchronizingPreview=true;
            try {text.Text=preview.Text;}
            finally {synchronizingPreview=false;}
        }
        void RefreshBackend() {
            bool cpuFallback;
            string engineStatus=BackendStatus.Current(gpu.Enabled && gpu.Checked,out cpuFallback);
            string names=string.Join(", ",installedPacks.Select(pack=>App.LanguageName(pack.Locale)).OrderBy(name=>name));
            string value=InterfaceText.Get("Built-in voices")+": "+catalogue.Count+". "+InterfaceText.Get("Imported voices")+": "+importedCount+"."+Environment.NewLine+
                (names.Length==0?"":InterfaceText.Format("Downloaded languages: {0}.",names)+Environment.NewLine)+engineStatus;
            if(backend.Text!=value)backend.Text=value;
            retryGpu.Enabled=gpu.Enabled && gpu.Checked && cpuFallback;
        }
        void RetryGpu() {
            try {
                BackendStatus.RequestGpuRetry();
                status.Announce("GPU retry requested. Apps using CPU fallback will try again when they next speak.");
            } catch(Exception error) {
                App.Log("Could not request a GPU retry: "+error.Message);
                status.Announce("Could not request a GPU retry. Current speech has not changed.");
            }
        }
        void OpenWebsite(string url) {
            try {Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
            catch(Exception error) {App.Log(error.Message);MessageBox.Show(this,"The website could not be opened in your default browser.","Phonon SAPI",MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
        bool changingInterface;
        void Save() {
            if(changingInterface)return;
            preferences.Gpu=gpu.Checked; preferences.Interval=new[]{"never","hourly","daily"}[Math.Max(0,interval.SelectedIndex)];
            preferences.Rate=(int)rate.Value;preferences.Pitch=(int)pitch.Value;preferences.Volume=(int)volume.Value;
            preferences.VolumeBoost=volumeBoost.Checked;
            preferences.TrebleGain=treble.SelectedIndex*3;
            preferences.PauseLength=Math.Max(0,pauseLength.SelectedIndex);
            preferences.SmoothSayAll=smoothSayAll.Checked;
            preferences.VoiceVariation=Math.Max(0,voiceVariation.SelectedIndex);
            var adapter=graphicsAdapter.SelectedItem as GraphicsChoice;
            if(adapter!=null)preferences.GraphicsAdapter=adapter.Id;
            preferences.PlayOnVoiceChange=playOnVoiceChange.Checked;
            var selected=voices.SelectedItem as Voice; if(selected!=null) preferences.Voice=selected.id;
            try {App.Save(preferences);} catch(Exception error) {App.Log(error.Message);}
        }
        void Play() {
            try {
                Stop(); var selected=voices.SelectedItem as Voice; if(selected==null || String.IsNullOrWhiteSpace(text.Text)) return;
                if(speech==null) speech=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice"));
                dynamic available=speech.GetVoices("",""); dynamic chosen=null;
                for(int i=0;i<(int)available.Count;i++) {dynamic item=available.Item(i);if(((string)item.Id).EndsWith("\\"+selected.id,StringComparison.OrdinalIgnoreCase)){chosen=item;break;}Marshal.FinalReleaseComObject(item);}
                if(chosen==null) {Marshal.FinalReleaseComObject(available);throw new InvalidOperationException("Install the SAPI voices first, then reopen your speech application.");}
                speech.Voice=chosen; Marshal.FinalReleaseComObject(chosen); Marshal.FinalReleaseComObject(available);
                speech.Rate=App.ToSapiControl((int)rate.Value); speech.Volume=(int)volume.Value;
                string input="<pitch absmiddle='"+App.ToSapiControl((int)pitch.Value).ToString(CultureInfo.InvariantCulture)+"'>"+System.Security.SecurityElement.Escape(text.Text)+"</pitch>";
                speech.Speak(input,9); status.Text="Speaking";
            } catch(Exception error) {MessageBox.Show(this,error.Message,"Phonon SAPI",MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
        void Stop() { try {if(speech!=null) speech.Speak("",3);status.Text="Ready";}catch(Exception error){App.Log(error.Message);} }
        void ReleaseSpeech() {
            Stop();
            if(speech==null)return;
            try{Marshal.FinalReleaseComObject(speech);}
            finally{speech=null;}
        }
        void Maintenance(bool remove) {
            Stop();
            if(packBatch.Busy) {
                MessageBox.Show(this,"Wait for the language operation to finish first.",Text,MessageBoxButtons.OK,MessageBoxIcon.Information);
                return;
            }
            if(MessageBox.Show(this,remove?"Remove Phonon SAPI and its voice registrations? Your saved preferences will be kept. This settings window will close.":"Repair the Phonon SAPI installation? This settings window will close. Close other applications using these voices first.","Phonon SAPI",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            try{WindowsInstaller.Maintenance(remove);Close();}catch(Exception error){MessageBox.Show(this,error.Message,"Phonon SAPI");}
        }
        async Task Check(bool manual) {
            if(checking || closing.IsCancellationRequested || (!manual && preferences.Interval=="never")) return;
            if(packBatch.Busy) {
                if(manual)MessageBox.Show(this,"Wait for the language operation to finish before checking for updates.",Text,MessageBoxButtons.OK,MessageBoxIcon.Information);
                return;
            }
            double hours=preferences.Interval=="hourly"?1:24;
            if(!manual && (DateTime.UtcNow-preferences.LastCheck).TotalHours<hours) return;
            checking=true;check.Enabled=false;
            preferences.LastCheck=DateTime.UtcNow;Save();
            var cancellation=closing.Token;
            bool preparingInstall=false;
            try {
                if(RestartUpdate.Notice()==RestartUpdate.PendingNotice) {
                    status.Text=RestartUpdate.PendingNotice;
                    if(manual && MessageBox.Show(this,status.Text+"\n\nCancel the scheduled update? Administrator approval is required.",
                        "Phonon SAPI update",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes) {
                        await Task.Run(()=>RestartUpdate.RequestCancel());
                        if(!cancellation.IsCancellationRequested)ShowStartupUpdateNotice();
                    }
                    return;
                }
                status.Text="Checking for updates..."; var update=await Updater.Check();
                if(cancellation.IsCancellationRequested) return;
                status.Text=update==null?"Phonon SAPI is up to date.":"Update available: "+update.version;
                if(update==null) {
                    if(manual)MessageBox.Show(this,status.Text,"Phonon SAPI updates",MessageBoxButtons.OK,MessageBoxIcon.Information);
                    return;
                }
                if(!manual && MessageBox.Show(this,"Install Phonon SAPI "+update.version+"?\n\n"+update.changes+"\n\nAdministrator permission will be requested. Once Windows Installer starts, this settings window will close. Reopen it from the Start menu afterward.","Phonon SAPI update",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
                preparingInstall=true;play.Enabled=false;ReleaseSpeech();
                WindowsInstaller.ResourceUser[] approved=null;
                Action<WindowsInstaller.ResourceUser[]> approve=users=>approved=users;
                var choice=await UpdatePreflight.Check(this,App.InstallRoot,value=>status.Text=value,App.Log,cancellation,true,approve);
                if(choice==UpdateChoice.Cancel)return;
                status.Text="Downloading and verifying update...";
                string installer=await Updater.Download(update,cancellation);
                if(choice==UpdateChoice.InstallNow)
                    choice=await UpdatePreflight.Check(this,App.InstallRoot,value=>status.Text=value,App.Log,cancellation,true,approve);
                if(choice==UpdateChoice.Cancel)return;
                if(choice==UpdateChoice.InstallAtRestart) {
                    if(MessageBox.Show(this,"Queue this update for the next Windows restart? Administrator approval is required. Phonon will not close apps or restart Windows for you.",
                        "Install Phonon SAPI at restart",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    await Task.Run(()=>RestartUpdate.Request(installer,update));
                    if(cancellation.IsCancellationRequested)return;
                    status.Text=RestartUpdate.PendingNotice;
                    ShowStartupUpdateNotice();
                    return;
                }
                if(packBatch.Busy)return;
                CooperativeUpdate.Start(installer,update,choice==UpdateChoice.CloseAppsAndInstall?approved:null);
                Close();
            } catch(OperationCanceledException) {} catch(Exception error) {
                App.Log(error.ToString());
                if(!cancellation.IsCancellationRequested) {
                    status.Text="Update failed. See the diagnostic log.";
                    if(manual || preparingInstall)MessageBox.Show(this,error.Message,"Phonon SAPI updates",MessageBoxButtons.OK,MessageBoxIcon.Error);
                }
            } finally {checking=false;if(!IsDisposed){check.Enabled=true;if(preparingInstall)play.Enabled=true;}}
        }
    }

    internal sealed class PreviewButton : Button {
        readonly string shortcut;
        internal PreviewButton(string label,string shortcut) {
            Text=label;this.shortcut=shortcut;AutoSize=true;AccessibleRole=AccessibleRole.PushButton;
        }
        protected override AccessibleObject CreateAccessibilityInstance() {return new PreviewAccessibleObject(this);}
        sealed class PreviewAccessibleObject : ControlAccessibleObject {
            readonly PreviewButton button;
            internal PreviewAccessibleObject(PreviewButton button):base(button){this.button=button;}
            public override string KeyboardShortcut {get{return button.shortcut;}}
        }
    }

    internal sealed class UpdateCheckButton : Button {
        internal const Keys ShortcutKeys=Keys.Shift|Keys.F1;
        public UpdateCheckButton() {Text="Check for updates";AccessibleRole=AccessibleRole.PushButton;}
        protected override AccessibleObject CreateAccessibilityInstance() {return new ShortcutAccessibleObject(this);}
        sealed class ShortcutAccessibleObject : Control.ControlAccessibleObject {
            public ShortcutAccessibleObject(UpdateCheckButton owner):base(owner) {}
            public override string KeyboardShortcut {get{return "Shift+F1";}}
        }
    }

    internal enum UpdateChoice { Cancel, InstallNow, InstallAtRestart, CloseAppsAndInstall }

    internal static class UpdatePreflight {
        internal static async Task<UpdateChoice> Check(IWin32Window owner,string installRoot,Action<string> status,Action<string> log,CancellationToken cancellation,bool allowRestart,
            Action<WindowsInstaller.ResourceUser[]> approveClose=null,bool setup=false) {
            int pid;
            using(var process=Process.GetCurrentProcess())pid=process.Id;
            while(!cancellation.IsCancellationRequested) {
                status("Checking for applications using Phonon...");
                var users=await Task.Run(()=>WindowsInstaller.FindResourceUsers(installRoot,pid),cancellation);
                if(cancellation.IsCancellationRequested)return UpdateChoice.Cancel;
                if(users.Length==0)return UpdateChoice.InstallNow;
                string[] blockers=WindowsInstaller.BlockerNames(users);
                log("Update blocked by: "+String.Join("; ",blockers));
                bool canClose=approveClose!=null && blockers.Length<=12 && users.Length<=32 && await Task.Run(()=>WindowsInstaller.CanRestart(users),cancellation);
                if(cancellation.IsCancellationRequested)return UpdateChoice.Cancel;
                var decision=Prompt(owner,blockers,canClose,allowRestart,setup);
                if(decision==DialogResult.Yes)return UpdateChoice.InstallAtRestart;
                if(decision==DialogResult.OK && canClose){approveClose(users);return UpdateChoice.CloseAppsAndInstall;}
                if(decision!=DialogResult.Retry) {
                    status("Update cancelled. Phonon SAPI was not changed.");
                    return UpdateChoice.Cancel;
                }
            }
            return UpdateChoice.Cancel;
        }
        internal static DialogResult Prompt(IWin32Window owner,string[] blockers,bool canClose,bool allowRestart,bool setup=false) {
            string message="These applications are using Phonon:\n\n"+String.Join("\n",blockers.Take(12));
            if(blockers.Length>12)message+="\nAnd "+(blockers.Length-12)+" more. See Diagnostics for the full list.";
            message+="\n\nIf your screen reader is listed, switch it to a different voice and keep it running. Save your work, close the other listed applications, then choose Retry.";
            if(canClose)message+="\n\nClose apps and update asks Windows to close and reopen the listed apps for you. Save your work first.";
            using(var dialog=CreateRestartChoices(message,canClose,allowRestart,setup))return dialog.ShowDialog(owner);
        }
        internal static Form CreateRestartChoices(string message,bool canClose=false,bool allowRestart=true,bool setup=false) {
            var dialog=new Form {Text=setup?"Phonon SAPI setup":"Phonon SAPI update blocked",StartPosition=FormStartPosition.CenterParent,
                ClientSize=new Size(550,290),MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.FixedDialog};
            var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(12)};
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var details=new TextBox {Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,
                AccessibleName="Applications using Phonon",Text=(message+
                    (allowRestart?"\n\nChoose Install at next restart to leave all apps running now.":"")).Replace("\n","\r\n")};
            var buttons=new FlowLayoutPanel {AutoSize=true,Dock=DockStyle.Fill};
            var retry=new Button {Text="&Retry",DialogResult=DialogResult.Retry,AutoSize=true};
            var restart=new Button {Text="&Install at next restart",DialogResult=DialogResult.Yes,AutoSize=true};
            var cancel=new Button {Text="Cancel",DialogResult=DialogResult.Cancel,AutoSize=true};
            buttons.Controls.Add(retry);
            if(allowRestart)buttons.Controls.Add(restart);
            if(canClose)buttons.Controls.Add(new Button {Text="&Close apps and update",DialogResult=DialogResult.OK,AutoSize=true});
            buttons.Controls.Add(cancel);
            layout.Controls.Add(details,0,0);layout.Controls.Add(buttons,0,1);dialog.Controls.Add(layout);
            dialog.CancelButton=cancel;dialog.Shown+=(s,e)=>{details.Focus();details.Select(0,0);};
            return dialog;
        }
    }
}

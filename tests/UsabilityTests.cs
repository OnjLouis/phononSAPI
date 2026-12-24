// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
namespace PhononSapi {
    public static class UsabilityTests {
        [DllImport("advapi32.dll")]
        static extern int RegOverridePredefKey(IntPtr key, IntPtr replacement);
        static readonly IntPtr CurrentUser=new IntPtr(unchecked((int)0x80000001));
        static int failures;
        static void Test(string name,Action test) {
            try {test();Console.WriteLine("PASS "+name);}
            catch(Exception error){failures++;Console.WriteLine("FAIL "+name+": "+(error.InnerException??error).Message);}
        }
        static void Assert(bool condition){if(!condition)throw new Exception("Unexpected result");}
        static object Call(Type type,string name,params object[] args){
            var method=type.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
            if(method==null)throw new Exception("Missing "+name);
            return method.Invoke(null,args);
        }
        static Preferences Parse(string json){return (Preferences)Call(typeof(App),"ParsePreferences",json);}
        sealed class LayoutWindow : Form {
            protected override bool ShowWithoutActivation {get{return true;}}
        }
        static void CheckMainLayout(MainForm form) {
            using(var window=new LayoutWindow {ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,
                    Location=new System.Drawing.Point(-30000,-30000),Font=form.Font}) {
                var viewport=form.Controls.OfType<Panel>().Single();
                var grid=viewport.Controls.OfType<TableLayoutPanel>().Single();
                form.Controls.Remove(viewport);
                window.Controls.Add(viewport);
                window.Show();Application.DoEvents();
                using(var enlarged=new System.Drawing.Font(window.Font.FontFamily,16)) {
                    foreach(var size in new[]{new System.Drawing.Size(720,740),form.MinimumSize}) {
                        window.Size=size;
                        foreach(var font in new[]{form.Font,enlarged}) {
                            window.Font=font;
                            viewport.AutoScrollPosition=System.Drawing.Point.Empty;
                            grid.PerformLayout();Application.DoEvents();
                            Assert(!viewport.HorizontalScroll.Visible && viewport.VerticalScroll.Visible);
                            foreach(Control control in grid.Controls) {
                                Assert(control.Left>=0 && control.Right<=grid.ClientSize.Width);
                                var button=control as Button;
                                if(button!=null)Assert(button.Height<80 && button.Width>=button.PreferredSize.Width);
                                if(control is FlowLayoutPanel)foreach(Button action in control.Controls.OfType<Button>()) {
                                    Assert(action.Right<=control.ClientSize.Width && action.Bottom<=control.ClientSize.Height);
                                    Assert(action.Height>=action.PreferredSize.Height);
                                }
                            }
                            viewport.AutoScrollPosition=new System.Drawing.Point(0,viewport.DisplayRectangle.Height);
                            var last=grid.Controls.Cast<Control>().OrderByDescending(grid.GetRow).First();
                            Assert(viewport.AutoScrollPosition.Y<0 && grid.Top+last.Bottom<=viewport.ClientSize.Height);
                        }
                    }
                }
            }
        }
        [STAThread]
        public static int Main(string[] args) {
            if(args.Length==1 && args[0]=="--https-probe") {
                using(var client=Updater.Client())using(var response=client.GetAsync("https://api.github.com/repos/gradium-ai/xn-ptts/releases/latest").GetAwaiter().GetResult()) {
                    response.EnsureSuccessStatusCode();Console.WriteLine("Secure HTTPS succeeded using system TLS defaults.");return 0;
                }
            }
            string fixtureKey=@"Software\PhononSapiUsabilityFixture-"+Guid.NewGuid().ToString("N");
            try {
                using(var key=Registry.CurrentUser.CreateSubKey(fixtureKey,RegistryKeyPermissionCheck.ReadWriteSubTree)) {
                    if(RegOverridePredefKey(CurrentUser,key.Handle.DangerousGetHandle())!=0)
                        throw new InvalidOperationException("Could not isolate the settings tests from the live registry.");
                    try {return RunTests(args[0]);}
                    finally {
                        if(RegOverridePredefKey(CurrentUser,IntPtr.Zero)!=0)
                            throw new InvalidOperationException("Could not release the isolated registry.");
                    }
                }
            } finally {Registry.CurrentUser.DeleteSubKeyTree(fixtureKey,false);}
        }
        static int RunTests(string folder) {
            Test("preview follows every voice language, including character voices",()=>{
                var preview=new PreviewSample();
                foreach(var row in new[]{new[]{"en-GB","Hello!"},new[]{"en-US","Hello!"},new[]{"en","Hello!"},
                    new[]{"fr-FR","Bonjour !"},new[]{"de-DE","Guten Tag!"},new[]{"pt-BR","Ol\u00e1!"},
                    new[]{"es-ES","\u00a1Hola!"},new[]{"es-MX","\u00a1Hola!"}}) {
                    preview.Follow(row[0]);
                    Assert(preview.Text.StartsWith(row[1],StringComparison.Ordinal) && !preview.IsCustom);
                }
            });
            Test("preview keeps edits and reset follows the new language",()=>{
                var preview=new PreviewSample();
                preview.Edit("My own text"); preview.Follow("fr-FR");
                Assert(preview.Text=="My own text" && preview.IsCustom);
                preview.Edit(""); preview.Follow("de-DE");
                Assert(preview.Text=="" && preview.IsCustom);
                preview.Reset("de-DE");
                Assert(preview.Text=="Guten Tag! So klingt Phonon auf Deutsch." && !preview.IsCustom);
            });
            Test("settings controls follow the selected voice and preserve typed text",()=>{
                const BindingFlags appFields=BindingFlags.Public|BindingFlags.Static;
                var dataField=typeof(App).GetField("Data",appFields);
                var folderField=typeof(App).GetField("Folder",appFields);
                string originalData=App.Data, originalFolder=App.Folder;
                string isolated=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(folder)),"settings-fixture");
                try {
                    dataField.SetValue(null,isolated);
                    folderField.SetValue(null,Path.GetFullPath(folder));
                    Assert(App.PreferencesFile==Path.Combine(isolated,"settings.json"));
                    using(var form=new MainForm()) {
                        var fields=BindingFlags.NonPublic|BindingFlags.Instance;
                        var voices=(ListBox)typeof(MainForm).GetField("voices",fields).GetValue(form);
                        var languages=(ComboBox)typeof(MainForm).GetField("languages",fields).GetValue(form);
                        var text=(TextBox)typeof(MainForm).GetField("text",fields).GetValue(form);
                        var reset=(Button)typeof(MainForm).GetField("resetSample",fields).GetValue(form);
                        var smooth=(CheckBox)typeof(MainForm).GetField("smoothSayAll",fields).GetValue(form);
                        var pause=(ComboBox)typeof(MainForm).GetField("pauseLength",fields).GetValue(form);
                        var volume=(NumericUpDown)typeof(MainForm).GetField("volume",fields).GetValue(form);
                        var boost=(CheckBox)typeof(MainForm).GetField("volumeBoost",fields).GetValue(form);
                        var retry=(Button)typeof(MainForm).GetField("retryGpu",fields).GetValue(form);
                        var backend=(TextBox)typeof(MainForm).GetField("backend",fields).GetValue(form);
                        Assert(retry.Text=="&Retry GPU" && retry.TabStop && !retry.Enabled &&
                            retry.TabIndex==backend.TabIndex+2 && retry.AccessibleName=="Retry GPU" &&
                            retry.AccessibilityObject.Role==AccessibleRole.PushButton);
                        Assert(!boost.Checked && boost.TabStop && boost.Parent==volume.Parent &&
                            boost.TabIndex==volume.TabIndex+2 && pause.TabIndex==boost.TabIndex+2 &&
                            boost.AccessibilityObject.Name=="Volume boost" &&
                            boost.AccessibilityObject.Role==AccessibleRole.CheckButton);
                        boost.Checked=true;
                        Assert(App.LoadPreferences().VolumeBoost);
                        using(var reopened=new MainForm())
                            Assert(((CheckBox)typeof(MainForm).GetField("volumeBoost",fields).GetValue(reopened)).Checked);
                        boost.Checked=false;
                        Assert(!App.LoadPreferences().VolumeBoost);
                        Assert(!smooth.Checked && smooth.TabStop && smooth.Parent==pause.Parent &&
                            smooth.TabIndex==pause.TabIndex+2 && smooth.AccessibilityObject.Name=="Smooth Say All" &&
                            smooth.AccessibilityObject.Role==AccessibleRole.CheckButton);
                        smooth.Checked=true;
                        Assert(Parse(File.ReadAllText(App.PreferencesFile)).SmoothSayAll);
                        smooth.Checked=false;
                        Assert(!Parse(File.ReadAllText(App.PreferencesFile)).SmoothSayAll);
                        voices.SelectedItem=voices.Items.Cast<Voice>().First(v=>v.locale=="fr-FR");
                        Assert(text.Text.StartsWith("Bonjour !",StringComparison.Ordinal));
                        text.Text="Keep this";
                        languages.SelectedItem=languages.Items.Cast<LanguageChoice>().First(v=>v.Locale=="es-ES");
                        Assert(text.Text=="Keep this");
                        typeof(Button).GetMethod("OnClick",fields).Invoke(reset,new object[]{EventArgs.Empty});
                        Assert(text.Text.StartsWith("\u00a1Hola!",StringComparison.Ordinal));
                        languages.SelectedIndex=0;
                        voices.SelectedItem=voices.Items.Cast<Voice>().First(v=>v.locale=="pt-BR");
                        Assert(text.Text.StartsWith("Ol\u00e1!",StringComparison.Ordinal));
                        CheckMainLayout(form);
                    }
                } finally {folderField.SetValue(null,originalFolder);dataField.SetValue(null,originalData);}
            });
            Test("neutral controls use 50",()=>Assert(new Preferences().Rate==50 && new Preferences().Pitch==50));
            Test("Volume boost is off in existing preferences",()=>Assert(!Parse("{}").VolumeBoost));
            Test("Smooth Say All requires opt-in and persists",()=>{
                var field=typeof(Preferences).GetField("SmoothSayAll");
                Assert(field!=null);
                Assert(!(bool)field.GetValue(Parse("{}")));
                var enabled=Parse("{\"SmoothSayAll\":true}");
                Assert((bool)field.GetValue(enabled));
                Assert((bool)field.GetValue(Parse(App.Json.Serialize(enabled))));
                Assert(!(bool)field.GetValue(Parse("{\"SmoothSayAll\":false}")));
            });
            Test("legacy settings retain effective controls",()=>{
                var old=Parse("{\"Rate\":5,\"Pitch\":-5,\"Volume\":80,\"Voice\":\"saved\"}");
                Assert(old.Rate==75 && old.Pitch==25 && old.Volume==80 && old.Voice=="saved");
                var again=Parse(App.Json.Serialize(old));Assert(again.Rate==75 && again.Pitch==25);
            });
            Test("new control endpoints stay intact",()=>{
                var current=Parse("{\"ControlScale\":2,\"Rate\":0,\"Pitch\":100}");Assert(current.Rate==0 && current.Pitch==100);
                Assert((int)Call(typeof(App),"ToSapiControl",0)==-10);
                Assert((int)Call(typeof(App),"ToSapiControl",50)==0);
                Assert((int)Call(typeof(App),"ToSapiControl",75)==5);
                Assert((int)Call(typeof(App),"ToSapiControl",100)==10);
            });
            Test("diagnostics are bounded and independent of Explorer",()=>{
                string path=Path.Combine(Path.GetDirectoryName(folder),"diagnostics-fixture");Directory.CreateDirectory(path);
                File.WriteAllText(Path.Combine(path,"host.log"),new string('x',300000)+"\nrecent entry\n");
                string text=(string)Call(typeof(App),"ReadDiagnostics",path);
                Assert(text.Contains("recent entry") && text.Length<140000);
            });
            Test("backend status distinguishes actual results",()=>{
                Assert(BackendStatus.Describe(new[]{Tuple.Create(2,(string)null)},true,false).Contains("GPU (Vulkan)"));
                Assert(BackendStatus.Describe(new[]{Tuple.Create(3,(string)null)},false,false).Contains("GPU disabled"));
                Assert(BackendStatus.Describe(new[]{Tuple.Create(4,(string)null)},true,false).Contains("CPU fallback"));
                Assert(BackendStatus.Describe(new Tuple<int,string>[0],true,false).Contains("Not initialized"));
            });
            Test("backend status reports the helper architecture",()=>{
                const ushort unknown=0, x64=0x8664, arm64=0xaa64;
                string native=BackendStatus.CpuLabel(x64,x64), emulated=BackendStatus.CpuLabel(x64,arm64);
                Assert(native=="CPU (native x64)");
                Assert(BackendStatus.CpuLabel(arm64,arm64)=="CPU (native ARM64)");
                Assert(emulated=="CPU (x64 emulated on ARM)");
                Assert(BackendStatus.CpuLabel(unknown,unknown)==null);
                Assert(BackendStatus.CpuLabel(unknown,arm64)==null);
                Assert(BackendStatus.ExecutableMachine(Path.Combine(folder,"PhononHost.exe"))==x64);
                Assert(BackendStatus.ExecutableMachine(Path.Combine(folder,"Manual.html"))==unknown);
                Assert(BackendStatus.Describe(new[]{Tuple.Create(3,native)},false,false)==native+".");
                Assert(BackendStatus.Describe(new[]{Tuple.Create(4,emulated)},true,false)
                    ==emulated+" (GPU initialization unavailable).");
                Assert(BackendStatus.Describe(new[]{Tuple.Create(2,(string)null),Tuple.Create(4,emulated)},true,false)
                    =="GPU (Vulkan); "+emulated+" (GPU initialization unavailable).");
            });
            Test("retry requests do not change GPU preference or adapter",()=>{
                using(var key=Registry.CurrentUser.CreateSubKey(App.ProductKey)) {
                    key.SetValue("UseGpu",1,RegistryValueKind.DWord);
                    key.SetValue("GraphicsAdapter",new String('a',32),RegistryValueKind.String);
                    BackendStatus.RequestGpuRetry();
                    BackendStatus.RequestGpuRetry();
                    Assert((int)key.GetValue("GpuRetryGeneration")==2 && (int)key.GetValue("UseGpu")==1 &&
                        (string)key.GetValue("GraphicsAdapter")==new String('a',32));
                }
            });
            Test("Sonic licence has one package location",()=>Assert(!File.Exists(Path.Combine(folder,"SONIC-LICENSE.txt")) && File.Exists(Path.Combine(folder,"Licenses","Sonic-APACHE.txt"))));
            Test("voice keys sort by language then name",()=>{
                var voices=App.Voices(folder);
                var groups=new Dictionary<string,int>{{"en-GB",0},{"en-US",1},{"en",2},{"fr-FR",3},{"de-DE",4},{"pt-BR",5},{"es-ES",6},{"es-MX",7}};
                Func<string,string> sortName=name=>String.Concat(name.Normalize(System.Text.NormalizationForm.FormD).Where(c=>Char.IsLetterOrDigit(c))).ToLowerInvariant();
                var expected=voices.OrderBy(v=>groups[v.locale]).ThenBy(v=>sortName(v.name),StringComparer.Ordinal).Select(v=>v.name);
                Assert(voices.OrderBy(v=>v.id,StringComparer.OrdinalIgnoreCase).Select(v=>v.name).SequenceEqual(expected));
                Assert(voices.All(v=>v.ToString().StartsWith(v.name+" (")));
            });
            Test("secure system TLS defaults configured",()=>{
                var config=File.ReadAllText(Path.Combine(folder,"PhononSAPI.exe.config"));
                Assert(config.Contains("DontEnableSystemDefaultTlsVersions=false") && config.Contains("DontEnableSchUseStrongCrypto=false"));
            });
            Test("release manual has product and support links without testing history",()=>{
                string manual=File.ReadAllText(Path.Combine(folder,"Manual.html"));
                foreach(string url in new[]{"https://github.com/OnjLouis/phononSAPI/releases/latest", "https://github.com/OnjLouis/phononNVDA", "https://github.com/OnjLouis/phononMac/releases/latest", "https://onj.me/software", "https://onj.me/donate"})Assert(manual.Contains("href=\""+url+"\""));
                Assert(!manual.Contains("testing candidate") && !manual.Contains("0.1.0") && !manual.Contains("0.1.1"));
                Assert(manual.Contains("add-on for NVDA has a separate voice library."));
                Assert(System.Text.RegularExpressions.Regex.Matches(manual,@"\bNVDA\b").Count==2);
                Assert(manual.Split(new[]{"<h2>Credits And Licences</h2>"},StringSplitOptions.None).Length==2);
            });
            Console.WriteLine("Usability regressions failed: "+failures);return failures==0?0:1;
        }
    }
}

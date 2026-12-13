// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace PhononSapi {
    internal static class LanguagePackDialogTests {
        static void Check(bool result,string description) {
            if(!result)throw new Exception(description);
        }
        [STAThread] public static void Main(string[] args) {
            using(var step=new Button {Text="Next voice"}) {
                MainForm.SetStep(step,"Giulia");
                Check(step.AccessibleName=="Next voice: Giulia" && step.Enabled,"Speak the destination, not just the button direction");
                MainForm.SetStep(step,null);
                Check(!step.Enabled && step.AccessibleName=="Next voice","A disabled button must not announce a stale destination");
            }
            Check(MainForm.AdjacentIndex(3,1,-1)==0 && MainForm.AdjacentIndex(3,1,1)==2 &&
                MainForm.AdjacentIndex(3,0,-1)==2 && MainForm.AdjacentIndex(3,2,1)==0 &&
                MainForm.AdjacentIndex(1,0,1)==-1 && MainForm.AdjacentIndex(3,-1,1)==-1,
                "Adjacent choices wrap only when there is more than one choice and a valid selection");
            var dutch=LanguagePack.All.Single(item=>item.Code=="nl");
            var swedish=LanguagePack.All.Single(item=>item.Code=="sv");
            var store=new LanguagePackStore(args[0]);
            var batch=new LanguagePackBatch(store);
            using(var dialog=new ManageLanguagesDialog(batch)) {
                var list=((FlowLayoutPanel)dialog.Controls[0]).Controls.OfType<ListView>().Single();
                Check(list.MultiSelect && list.TabStop && list.AccessibleName=="Languages","The pack list must be named and keyboard reachable");
                Check(list.Items.Count==10 && list.Columns.Count==3,"All published packs need status and size columns");
                Check(list.Items.Cast<ListViewItem>().All(row=>row.SubItems[2].Text=="Available"),"Use an empty test cache");
                var buttons=((FlowLayoutPanel)dialog.Controls[0]).Controls.OfType<FlowLayoutPanel>().Single();
                var select=buttons.Controls.OfType<Button>().Single(button=>button.Text=="Select &all");
                Check(select.TabStop && list.Handle!=IntPtr.Zero,"Select all is reachable without a keyboard shortcut");
                var click=typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic);
                click.Invoke(select,new object[]{EventArgs.Empty});
                Check(list.SelectedItems.Count==10 && select.Text=="C&lear selection","Select all does not start a download");
                Check(!batch.Busy,"Selection is independent of downloads");
                click.Invoke(select,new object[]{EventArgs.Empty});
                Check(list.SelectedItems.Count==0 && select.Text=="Select &all","Clear selection selects no packs");
            }
            foreach(var pack in new[]{dutch,swedish})
                using(var input=File.OpenRead(Path.Combine(args[1],"phonon-"+pack.Code+".zip")))
                    store.Install(pack,input,CancellationToken.None,null);
            using(var reopened=new ManageLanguagesDialog(batch)) {
                var list=((FlowLayoutPanel)reopened.Controls[0]).Controls.OfType<ListView>().Single();
                Check(list.Items.Cast<ListViewItem>().Single(row=>row.Tag==dutch).SubItems[2].Text=="Installed","Reopening shows installed shared packs");
                Check(list.Items.Cast<ListViewItem>().Take(2).All(row=>row.SubItems[2].Text=="Installed"),
                    "Installed packs are listed first when the manager opens");
                batch.Start(new[]{dutch,swedish},true);
                Check(batch.Busy,"The batch starts independently of the dialog");
            }
            using(var reopened=new ManageLanguagesDialog(batch)) {
                var list=((FlowLayoutPanel)reopened.Controls[0]).Controls.OfType<ListView>().Single();
                Check(list.Items.Cast<ListViewItem>().Single(row=>row.Tag==swedish).SubItems[2].Text=="Queued","A reopened dialog sees the same active batch");
            }
            var timer=Stopwatch.StartNew();
            while(batch.Busy && timer.Elapsed<TimeSpan.FromSeconds(10)){Application.DoEvents();Thread.Sleep(10);}
            Check(!batch.Busy && !store.Installed(dutch) && !store.Installed(swedish),"Closing the dialogue does not cancel background removal");
            var sample=new PreviewSample();
            sample.Follow("nl-NL");Check(sample.Text.Contains("Nederlands"),"Dutch preview text");
            sample.Follow("hi-IN");Check(sample.Text.StartsWith("\u0928\u092e"),"Hindi preview text");
            sample.Edit("My sample");sample.Follow("sv-SE");Check(sample.Text=="My sample","Preserve user preview text");
            Console.WriteLine("SAPI language list and previews passed");
        }
    }
}

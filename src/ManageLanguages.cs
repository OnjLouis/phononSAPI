// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PhononSapi {
    internal sealed class LanguagePackBatch {
        readonly LanguagePackStore store;
        readonly Dictionary<LanguagePack,string> status=new Dictionary<LanguagePack,string>();
        CancellationTokenSource cancellation;
        public Task Work {get;private set;}
        public bool Busy {get {return cancellation!=null;}}
        public bool Removing {get;private set;}
        public event Action<LanguagePack> DownloadReady;
        public LanguagePackBatch(LanguagePackStore store) {this.store=store;}
        public string Status(LanguagePack item) {
            string value;
            return status.TryGetValue(item,out value)?value:
                store.RemovalPending(item)?"Removal incomplete":store.Installed(item)?"Installed":"Available";
        }
        public bool CanDownload(LanguagePack item) {return !store.Installed(item) && !store.RemovalPending(item);}
        public bool CanRemove(LanguagePack item) {return store.Installed(item) || store.RemovalPending(item);}
        public bool IsInstalled(LanguagePack item) {return store.Installed(item);}
        public void Cancel() {if(cancellation!=null)cancellation.Cancel();}
        public void Start(LanguagePack[] items,bool remove) {
            if(Busy || items.Length==0)return;
            status.Clear();
            foreach(var item in items)status[item]="Queued";
            cancellation=new CancellationTokenSource();
            Removing=remove;
            Work=Run(items,remove,cancellation.Token);
        }
        async Task Run(LanguagePack[] items,bool remove,CancellationToken cancel) {
            try {
                foreach(var item in items) {
                    bool downloaded=false;
                    try {
                        cancel.ThrowIfCancellationRequested();
                        status[item]=remove?"Removing":"Downloading";
                        if(remove)await Task.Run(()=>store.Remove(item));
                        else {
                            int last=-1;
                            IProgress<int> progress=new Progress<int>(percent=>{
                                string value;
                                if(cancellation!=null && cancel==cancellation.Token &&
                                   status.TryGetValue(item,out value) && value.StartsWith("Downloading",StringComparison.Ordinal))
                                    status[item]="Downloading, "+percent+" percent";
                            });
                            await Task.Run(()=>store.Download(item,cancel,count=>{
                                int percent=(int)Math.Min(99,count*100/item.Size);
                                if(percent!=last){last=percent;progress.Report(percent);}
                            }));
                        }
                        status.Remove(item);
                        downloaded=!remove;
                    } catch(OperationCanceledException) {
                        status[item]=cancel.IsCancellationRequested?"Cancelled":"Download timed out";
                    } catch(Exception error) {
                        App.Log("Language pack "+item.Code+": "+error.Message);
                        status[item]=cancel.IsCancellationRequested?"Cancelled":
                            (remove?"Removal failed: ":"Download failed: ")+error.Message;
                    }
                    if(downloaded && DownloadReady!=null)DownloadReady(item);
                }
            } finally {cancellation.Dispose();cancellation=null;}
        }
    }

    internal sealed class PackActivityLabel : Label {
        public void Announce(string message) {
            Text=message;
            if(Visible && IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.SystemAlert,-1);
        }
    }

    internal sealed class ManageLanguagesDialog : Form {
        readonly LanguagePackBatch batch;
        readonly ListView packs=new ListView {View=View.Details,MultiSelect=true,FullRowSelect=true,HideSelection=false,
            AccessibleName="Languages",Width=680,Height=295};
        readonly Button selectAll=new Button {Text="Select &all",AutoSize=true};
        readonly Button download=new Button {Text="&Download",AutoSize=true};
        readonly Button remove=new Button {Text="&Remove",AutoSize=true};
        readonly Button cancel=new Button {Text="Cancel &operation",AutoSize=true};
        readonly Button close=new Button {Text="&Close",AutoSize=true,DialogResult=DialogResult.Cancel};
        readonly PackActivityLabel completion=new PackActivityLabel {AutoSize=true};
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer {Interval=700};
        public ManageLanguagesDialog(LanguagePackBatch batch) {
            this.batch=batch;
            Text=InterfaceText.Get("Manage Languages");StartPosition=FormStartPosition.CenterParent;AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;
            var layout=new FlowLayoutPanel {FlowDirection=FlowDirection.TopDown,AutoSize=true,WrapContents=false,Padding=new Padding(12)};
            packs.Columns.Add(InterfaceText.Get("Language"),180);packs.Columns.Add(InterfaceText.Get("Download size"),105);packs.Columns.Add(InterfaceText.Get("Status"),385);
            foreach(var item in LanguagePack.All.OrderByDescending(batch.IsInstalled).ThenBy(LanguageName)) {
                var row=new ListViewItem(LanguageName(item)) {Tag=item};
                row.SubItems.Add((item.Size/1000000.0).ToString("0.0",CultureInfo.CurrentCulture)+" MB");
                row.SubItems.Add("");packs.Items.Add(row);
            }
            layout.Controls.Add(packs);
            layout.Controls.Add(completion);
            var buttons=new FlowLayoutPanel {AutoSize=true};buttons.Controls.AddRange(new Control[]{selectAll,download,remove,cancel,close});
            layout.Controls.Add(buttons);Controls.Add(layout);CancelButton=close;
            InterfaceText.Apply(this);
            download.Click+=(s,e)=>Start(false);remove.Click+=(s,e)=>Start(true);
            selectAll.Click+=(s,e)=>SetAll(packs.SelectedItems.Count!=packs.Items.Count);
            packs.KeyDown+=(s,e)=>{
                if(e.Control && e.KeyCode==Keys.A){SetAll(true);e.SuppressKeyPress=true;}
            };
            cancel.Click+=(s,e)=>batch.Cancel();
            packs.SelectedIndexChanged+=(s,e)=>RefreshButtons();
            timer.Tick+=(s,e)=>RefreshRows();
            Shown+=(s,e)=>{packs.Items[0].Selected=true;packs.Focus();timer.Start();};
            FormClosed+=(s,e)=>timer.Dispose();
            RefreshRows();
        }
        static string LanguageName(LanguagePack pack) {return App.LanguageName(pack.Locale);}
        public void AnnounceReady(string message) {completion.Announce(message);}
        IEnumerable<LanguagePack> Selected() {return packs.SelectedItems.Cast<ListViewItem>().Select(row=>(LanguagePack)row.Tag);}
        void SetAll(bool select) {
            packs.BeginUpdate();
            try {
                foreach(ListViewItem row in packs.Items)row.Selected=select;
            } finally {packs.EndUpdate();}
            RefreshButtons();
        }
        void RefreshButtons() {
            string selectionLabel=packs.SelectedItems.Count==packs.Items.Count?"C&lear selection":"Select &all";
            if(InterfaceText.Language!="en")selectionLabel=InterfaceText.Get(selectionLabel.Replace("&",""));
            if(selectAll.Text!=selectionLabel)selectAll.Text=selectionLabel;
            selectAll.Enabled=packs.Items.Count>0;
            download.Enabled=!batch.Busy && Selected().Any(batch.CanDownload);
            remove.Enabled=!batch.Busy && Selected().Any(batch.CanRemove);
            cancel.Enabled=batch.Busy;
        }
        void RefreshRows() {
            foreach(ListViewItem row in packs.Items) {
                string value=InterfaceText.Get(batch.Status((LanguagePack)row.Tag));
                if(row.SubItems[2].Text!=value)row.SubItems[2].Text=value;
            }
            RefreshButtons();
        }
        void Start(bool removing) {
            var items=Selected().Where(item=>removing?batch.CanRemove(item):batch.CanDownload(item)).ToArray();
            if(removing && items.Length>0 && MessageBox.Show(this,
                "Remove these language packs from Phonon SAPI and Phonon for NVDA?",
                Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            batch.Start(items,removing);
            packs.Focus();RefreshRows();
        }
    }
}

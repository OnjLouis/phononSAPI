// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.CompilerServices;

namespace PhononSapi {
    internal static partial class InterfaceText {
        internal static string Language { get; private set; }
        internal static string Select(string chosen) {
            var code=String.IsNullOrEmpty(chosen)?CultureInfo.CurrentUICulture.TwoLetterISOLanguageName:chosen;
            if(code=="no" || code=="nn")code="nb";
            Language=translations.ContainsKey(code)?code:"en";
            return translations.ContainsKey(chosen??"")?chosen:"";
        }
        internal static string Get(string label) {
            string translated;
            return Language!=null && translations[Language].TryGetValue(label,out translated)?translated:label;
        }
        internal static string Format(string label,params object[] values) {
            return String.Format(Get(label),values);
        }
        internal static string DisplayLanguage(string locale) {
            if(locale=="en")return Get("English Character Voices");
            CultureInfo culture;
            try {culture=CultureInfo.GetCultureInfo(locale);} catch(CultureNotFoundException) {return locale;}
            var name=culture.Parent.NativeName;
            if(locale=="en-GB" || locale=="en-US" || locale=="es-ES" || locale=="es-MX" || locale=="pt-BR")
                name+=" ("+new RegionInfo(locale).NativeName+")";
            return name;
        }
        static readonly ConditionalWeakTable<Control,string> original=new ConditionalWeakTable<Control,string>();
        internal static void Apply(Form form) {
            if(Language==null)return;
            form.SuspendLayout();
            form.RightToLeft=Language=="ar"?RightToLeft.Yes:RightToLeft.No;
            form.RightToLeftLayout=Language=="ar";
            var controls=Children(form).Where(c=>c is Button || c is CheckBox || c is Label && !(c is PackActivityLabel)).ToArray();
            var used=new HashSet<char>();
            foreach(var c in controls) {
                string source=original.GetValue(c,control=>control.Text);
                var label=source.TrimEnd(':','.');
                if(label.Length==0)continue;
                string raw=label.Replace("&","");
                if(raw=="Retry GPU now" && Language!="en")raw="Retry GPU";
                string value=Language=="en"?label:Get(raw);
                if(Language!="en" && label.Contains("&")) {
                    int index=0;
                    while(index<value.Length && (!Char.IsLetter(value[index]) || used.Contains(Char.ToUpperInvariant(value[index]))))index++;
                    if(index==value.Length)index=-1;
                    if(index>=0) {
                        used.Add(Char.ToUpperInvariant(value[index]));
                        value=value.Insert(index,"&");
                    }
                }
                c.Text=value+source.Substring(label.Length);
                if(c is Button && c.AccessibleName!=null)c.AccessibleName=Language=="en"?raw:Get(raw);
                if(c is Label && c.Parent is TableLayoutPanel) {
                    var table=(TableLayoutPanel)c.Parent;
                    var target=table.GetControlFromPosition(1,table.GetRow(c));
                    if(target!=null)target.AccessibleName=Language=="en"?raw:Get(raw);
                }
            }
            form.ResumeLayout(true);
        }
        internal static void Choices(ComboBox box,params string[] labels) {
            int selected=box.SelectedIndex;
            box.BeginUpdate();
            try {
                box.Items.Clear();
                box.Items.AddRange(labels.Select(Get).Cast<object>().ToArray());
                box.SelectedIndex=selected;
            } finally {box.EndUpdate();}
        }
        internal static readonly string[] Codes={"","en","ar","de","es","fi","fr","hi","it","ja","ko","nb","nl","pl","pt","sv"};
        internal static void Languages(ComboBox box,string code) {
            box.BeginUpdate();
            try {
                box.Items.Clear();
                box.Items.Add(Get("System default"));
                foreach(var lang in Codes.Skip(1))box.Items.Add(CultureInfo.GetCultureInfo(lang).NativeName);
                box.SelectedIndex=Math.Max(0,Array.IndexOf(Codes,code));
            } finally {box.EndUpdate();}
        }
        static IEnumerable<Control> Children(Control parent) {
            foreach(Control control in parent.Controls) {
                yield return control;
                foreach(var child in Children(control))yield return child;
            }
        }
        internal static void Help(Form owner) {
            Action manual=()=>Process.Start(new ProcessStartInfo(Path.Combine(App.Folder,"Manual.html")){UseShellExecute=true});
            if(Language=="en"){manual();return;}
            using(var dialog=new Form {Text=Get("Phonon Help"),Size=new Size(610,510),StartPosition=FormStartPosition.CenterParent,
                RightToLeft=Language=="ar"?RightToLeft.Yes:RightToLeft.No,RightToLeftLayout=Language=="ar"})
            using(var copy=new TextBox {ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,
                AccessibleName=Get("Phonon Help"),Text=String.Join(Environment.NewLine+Environment.NewLine,
                new[]{"chooser","guide","tone","spoken","preview","calendar","notation","positions"}.Select(Get))})
            using(var actions=new FlowLayoutPanel {Dock=DockStyle.Bottom,AutoSize=true})
            using(var full=new Button {AutoSize=true,Text=Get("manual")})
            using(var close=new Button {AutoSize=true,Text=Get("Close"),DialogResult=DialogResult.Cancel}) {
                full.Click+=(s,e)=>manual();
                actions.Controls.AddRange(new Control[]{full,close});
                dialog.Controls.Add(copy);dialog.Controls.Add(actions);
                dialog.CancelButton=close;dialog.ActiveControl=copy;
                copy.Select(0,0);dialog.ShowDialog(owner);
            }
        }
    }
}

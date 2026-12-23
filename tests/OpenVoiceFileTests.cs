// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Windows.Forms;

namespace PhononSapi {
    public static class OpenVoiceFileTests {
        [STAThread]
        public static int Main(string[] args) {
            string root=Path.GetFullPath(args[0]);
            Directory.CreateDirectory(root);
            string file=Path.Combine(root,"A voice with spaces.SAFETENSORS");
            File.WriteAllBytes(file,new byte[]{1,2,3});
            try {
                byte[] draft=ImportedVoices.ReadSource(file);
                using(var form=new ImportVoiceDialog("",draft,Path.GetFileNameWithoutExtension(file),null,new[]{"en-GB"})) {
                    var confirm=(Button)form.AcceptButton;
                    if(form.VoiceName!="A voice with spaces" || form.Locale!=null || confirm.Enabled)
                        throw new InvalidOperationException("The file name should be prefilled, and Import must wait for a language.");
                }
                var store=new ImportedVoices(root,root);
                bool rejected=false;
                try {
                    string locale;
                    ImportVoiceDialog.ImportFile(store,Path.Combine(root,"other.bin"),null,out locale);
                } catch(InvalidDataException) {rejected=true;}
                if(!rejected || File.ReadAllBytes(file).Length!=3 || Directory.Exists(Path.Combine(root,"ImportedVoices")))
                    throw new InvalidOperationException("A file open must not change or import a voice without confirmation.");
            } finally {File.Delete(file);}
            Console.WriteLine("Explorer import name, unselected language, and rejected extension passed.");
            return 0;
        }
    }
}

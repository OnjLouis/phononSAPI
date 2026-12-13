// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace PhononSapi {
    internal static class LanguagePackStoreTests {
        static void Check(bool result,string description) {
            if(!result)throw new Exception(description);
        }
        static byte[] Archive(string[] names) {
            using(var bytes=new MemoryStream()) {
                using(var archive=new ZipArchive(bytes,ZipArchiveMode.Create,true)) {
                    foreach(string name in names)using(var entry=archive.CreateEntry(name).Open())entry.WriteByte(42);
                }
                return bytes.ToArray();
            }
        }
        static LanguagePack Fixture(byte[] data) {
            using(var sha=SHA256.Create())
                return new LanguagePack("nl","nl-NL",data.Length,BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant(),"Ingrid");
        }
        static void Reject<T>(Action run) where T : Exception {
            try {run();} catch(T) {return;}
            throw new Exception("Expected "+typeof(T).Name);
        }
        public static void Main(string[] args) {
            string root=Path.GetFullPath(args[0]);
            var store=new LanguagePackStore(root);
            if(args.Length>1 && args[1]=="--download") {
                var dutch=LanguagePack.All.Single(item=>item.Code=="nl");
                using(var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(2)))
                    store.Download(dutch,timeout.Token,null).GetAwaiter().GetResult();
                Check(store.Installed(dutch),"The public download must publish a verified pack");
                store.Remove(dutch);
                Check(!Directory.EnumerateFileSystemEntries(root).Any(),"The HTTP fixture should be empty after removal");
                Console.WriteLine("SAPI public Dutch download passed");
                return;
            }
            var names=new[]{"config.json","tokenizer.json","model.safetensors","default-voice.safetensors",
                "NOTICE.txt","LICENSE-model.txt","LICENSE-voices.txt","voices/Ingrid.safetensors"};
            var bytes=Archive(names);
            var pack=Fixture(bytes);
            var invalid=Archive(names.Concat(new[]{"../outside"}).ToArray());
            Reject<InvalidDataException>(()=>store.Install(Fixture(invalid),new MemoryStream(invalid),CancellationToken.None,null));
            byte[] corrupt=(byte[])bytes.Clone();corrupt[0]^=1;
            Reject<InvalidDataException>(()=>store.Install(pack,new MemoryStream(corrupt),CancellationToken.None,null));
            Reject<OperationCanceledException>(()=>store.Install(pack,new MemoryStream(bytes),new CancellationToken(true),null));
            Check(!store.Installed(pack),"Rejected archives must never publish a token");
            Check(!Directory.EnumerateFileSystemEntries(root).Any(),"Rejected archives must not leave staging");
            store.Install(pack,new MemoryStream(bytes),CancellationToken.None,null);
            string target=Path.Combine(root,"nl-"+pack.Digest);
            Check(store.Installed(pack),"Verified pack should be visible");
            Check(File.ReadAllText(Path.Combine(target,".pack-sha256"))==pack.Digest,"NVDA-compatible marker");
            store.Install(pack,Stream.Null,CancellationToken.None,null);
            string unknown=Path.Combine(target,"Keep me.txt");File.WriteAllText(unknown,"unknown");
            Reject<InvalidDataException>(()=>store.Remove(pack));
            Check(File.Exists(unknown) && store.Installed(pack),"Removal must not delete unknown files");
            File.Delete(unknown);
            Directory.Move(target,Path.Combine(root,".removing-nl-"+pack.Digest));
            Check(!store.Installed(pack) && store.RemovalPending(pack),"Interrupted removal must hide the pack and be retryable");
            store.Remove(pack);
            Check(!Directory.EnumerateFileSystemEntries(root).Any(),"Removal should leave no language files");
            Console.WriteLine("SAPI shared pack store tests passed");
            if(args.Length>1)foreach(var published in LanguagePack.All) {
                using(var input=File.OpenRead(Path.Combine(args[1],"phonon-"+published.Code+".zip")))
                    store.Install(published,input,CancellationToken.None,null);
                Check(store.Installed(published),"Published pack was not recognized: "+published.Code);
                store.Remove(published);
                Check(!Directory.EnumerateFileSystemEntries(root).Any(),"Published pack left files: "+published.Code);
                Console.WriteLine("Published pack validated: "+published.Code);
            }
        }
    }
}

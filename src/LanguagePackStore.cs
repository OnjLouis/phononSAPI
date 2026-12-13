// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PhononSapi {
    internal sealed class LanguagePack {
        public readonly string Code,Locale,Digest;
        public readonly long Size;
        public readonly string[] Voices;
        public LanguagePack(string code,string locale,long size,string digest,params string[] voices) {
            Code=code;Locale=locale;Size=size;Digest=digest;Voices=voices;
        }
        public string Folder {get {return Code+"-"+Digest;}}
        public IEnumerable<string> Members() {
            return new[]{"config.json","tokenizer.json","model.safetensors","default-voice.safetensors",
                "NOTICE.txt","LICENSE-model.txt","LICENSE-voices.txt"}.Concat(Voices.Select(name=>"voices/"+name+".safetensors"));
        }
        // Values match the Windows NVDA pack publication and native adapter's catalogue.
        public static readonly LanguagePack[] All={
            new LanguagePack("ar","ar-SA",105007720,"ffa63f9eb6c6b9aeefd621bb8b0d2e3daa4c26d27fafeae54f62c798849a2ae2","Asma","Zainab","Tala","Ammar","Bilal","Suhaib"),
            new LanguagePack("fi","fi-FI",104755239,"4e3c27dc9849b5849af4609ab0e31bc3b389d064cfac6c34b45c866ccef754d2","Emmi","Aino","Sami","Petri","Juha"),
            new LanguagePack("hi","hi-IN",105004256,"28e2d464bd29b8da21355158048a3c16186f3f40de78b5a0cc1af94f71dcc76d","Neha","Priya","Shreya","Siddharth","Aditya","Rahul"),
            new LanguagePack("it","it-IT",104829570,"71f14e2eef76833c97525aa16ccf06afe7dd541e507aeb126d42768bbcd79336","Giulia","Martina","Francesca","Luca","Matteo","Corrado"),
            new LanguagePack("ja","ja-JP",104985227,"df8744099cdb01569e80cb9bf37afe557b934ca4ee10ca7f5d66e6443701f7d2","Yui","Rina","Haruka","Kenji","Takumi","Haruto"),
            new LanguagePack("ko","ko-KR",104990532,"11c3a4e13e67b3e6bb0a79849d54421eee3ebb4aa48295443b7663c34180dd0f","Yerin","Mijin","Hyesun","Hyunwoo","Jinwoo","Kyungmin"),
            new LanguagePack("nl","nl-NL",104916131,"bf954884f1149aa8a9834a888be7834e9a4a5f066b350fcedf7cf920abb46fe7","Ingrid","Eva","Annemiek","Thijs","Rutger","Maarten"),
            new LanguagePack("no","nb-NO",104745431,"f4c4f50003ce893b8a3e6bcb2d226d9e5424bbdbd063873927fd897c74288940","Hanne","Marte","Eirik","Morten","Kjetil"),
            new LanguagePack("pl","pl-PL",104999166,"6c9638c57c7ffd0a27f4bbf9b4882170c95eddab205ba038933aea9b5255ba83","Karolina","Marta","Natalia","Pawe\u0142","\u0141ukasz","Micha\u0142"),
            new LanguagePack("sv","sv-SE",104998197,"e8b6f8cc672672e957573a95bffe0a0cacf673aa83dbe083c8ed5da28fdf3cd7","Mattias","Gustav","Fredrik","Lovisa","Maja","Saga")
        };
    }

    internal sealed class LanguagePackStore {
        const int BlockSize=256*1024;
        const long MaxPackBytes=160L*1024*1024;
        const string Marker=".pack-sha256";
        const string DownloadRoot="https://github.com/OnjLouis/phononNVDA/releases/download/language-packs-v1/";
        readonly string root;
        public LanguagePackStore(string root) {this.root=Path.GetFullPath(root);}
        public static LanguagePackStore ForCurrentUser() {
            return new LanguagePackStore(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Phonon","language-packs"));
        }
        static FileAttributes? Attributes(string path) {
            try {return File.GetAttributes(path);}
            catch(FileNotFoundException) {return null;}
            catch(DirectoryNotFoundException) {return null;}
        }
        static bool Ordinary(string path,bool folder) {
            var attributes=Attributes(path);
            return attributes.HasValue && (attributes.Value&(FileAttributes.Directory|FileAttributes.ReparsePoint))==(folder?FileAttributes.Directory:0);
        }
        bool RootAvailable() {return Ordinary(Path.GetDirectoryName(root),true) && Ordinary(root,true);}
        string Target(LanguagePack item) {return Path.Combine(root,item.Folder);}
        internal string InstalledPath(LanguagePack item) {return Installed(item)?Target(item):null;}
        string Retired(LanguagePack item) {return Path.Combine(root,".removing-"+item.Folder);}
        public bool RemovalPending(LanguagePack item) {
            try {return RootAvailable() && Ordinary(Retired(item),true);}
            catch(IOException) {return false;}
            catch(UnauthorizedAccessException) {return false;}
        }
        public bool Installed(LanguagePack item) {
            var target=Target(item);var marker=Path.Combine(target,Marker);
            try {
                if(!RootAvailable() || !Ordinary(target,true) || !Ordinary(Path.Combine(target,"voices"),true) || !Ordinary(marker,false))return false;
                using(var file=File.OpenRead(marker)) {
                    if(file.Length!=item.Digest.Length)return false;
                    foreach(char ch in item.Digest)if(file.ReadByte()!=ch)return false;
                }
                return item.Members().All(name=>Ordinary(Path.Combine(target,name),false));
            } catch(IOException) {return false;}
            catch(UnauthorizedAccessException) {return false;}
        }
        void EnsureRoot() {
            foreach(string path in new[]{Path.GetDirectoryName(root),root}) {
                if(!Attributes(path).HasValue)Directory.CreateDirectory(path);
                if(!Ordinary(path,true))throw new IOException("The language pack folder is redirected.");
            }
        }
        public async Task Download(LanguagePack item,CancellationToken cancel,Action<long> progress) {
            if(Installed(item))return;
            using(var client=new HttpClient())
            using(var request=new HttpRequestMessage(HttpMethod.Get,DownloadRoot+"phonon-"+item.Code+".zip"))
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel)) {
                request.Headers.UserAgent.ParseAdd("Phonon-SAPI-Language-Packs/1.0");
                timeout.CancelAfter(TimeSpan.FromMinutes(20));
                using(var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false)) {
                    response.EnsureSuccessStatusCode();
                    if(response.RequestMessage.RequestUri.Scheme!=Uri.UriSchemeHttps ||
                        (response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength!=item.Size))
                        throw new InvalidDataException("The download size or address did not match the language pack.");
                    using(var stop=timeout.Token.Register(response.Dispose))
                    using(var source=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        await InstallAsync(item,source,timeout.Token,progress).ConfigureAwait(false);
                }
            }
        }
        internal void Install(LanguagePack item,Stream source,CancellationToken cancel,Action<long> progress) {
            InstallAsync(item,source,cancel,progress).GetAwaiter().GetResult();
        }
        async Task InstallAsync(LanguagePack item,Stream source,CancellationToken cancel,Action<long> progress) {
            EnsureRoot();
            if(Installed(item))return;
            if(Attributes(Retired(item)).HasValue)throw new IOException("Finish removing this language before downloading it again.");
            string stage=Path.Combine(root,".incoming-sapi-"+Guid.NewGuid().ToString("N"));
            var archive=Path.Combine(stage,"model.zip.part");var unpacked=Path.Combine(stage,"extracted");
            Directory.CreateDirectory(stage);
            try {
                var buffer=new byte[BlockSize];long size=0;
                using(var digest=SHA256.Create())
                using(var output=new FileStream(archive,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    while(true) {
                        cancel.ThrowIfCancellationRequested();
                        int count=await source.ReadAsync(buffer,0,buffer.Length,cancel).ConfigureAwait(false);
                        if(count==0)break;
                        size+=count;
                        if(size>item.Size)throw new InvalidDataException("The download is larger than expected.");
                        digest.TransformBlock(buffer,0,count,buffer,0);
                        output.Write(buffer,0,count);
                        if(progress!=null)progress(size);
                    }
                    digest.TransformFinalBlock(buffer,0,0);
                    if(size!=item.Size || BitConverter.ToString(digest.Hash).Replace("-","").ToLowerInvariant()!=item.Digest)
                        throw new InvalidDataException("The download did not match the expected checksum.");
                }
                Unpack(item,archive,unpacked,buffer,cancel);
                cancel.ThrowIfCancellationRequested();
                try {Directory.Move(unpacked,Target(item));}
                catch(IOException) {if(!Installed(item))throw;}
            } finally {
                if(Directory.Exists(unpacked))DeleteKnown(unpacked,item);
                File.Delete(archive);
                Directory.Delete(stage);
            }
        }
        static void Unpack(LanguagePack item,string archive,string destination,byte[] buffer,CancellationToken cancel) {
            var expected=new HashSet<string>(item.Members(),StringComparer.Ordinal);
            using(var package=ZipFile.OpenRead(archive)) {
                long total=0;
                foreach(var entry in package.Entries) {
                    int unixType=(entry.ExternalAttributes>>16)&0xF000;
                    if(!expected.Remove(entry.FullName) || (unixType!=0 && unixType!=0x8000) || entry.Length<=0 || entry.Length>MaxPackBytes-total)
                        throw new InvalidDataException("Unexpected files in the language pack.");
                    total+=entry.Length;
                }
                if(expected.Count!=0)throw new InvalidDataException("Some language pack files are missing.");
                Directory.CreateDirectory(Path.Combine(destination,"voices"));
                foreach(var entry in package.Entries) {
                    cancel.ThrowIfCancellationRequested();
                    using(var input=entry.Open())
                    using(var output=new FileStream(Path.Combine(destination,entry.FullName),FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                        long remaining=entry.Length;
                        for(int count;(count=input.Read(buffer,0,buffer.Length))!=0;) {
                            cancel.ThrowIfCancellationRequested();
                            remaining-=count;
                            if(remaining<0)throw new InvalidDataException("A language pack file is larger than expected.");
                            output.Write(buffer,0,count);
                        }
                        if(remaining!=0)throw new InvalidDataException("A language pack file is incomplete.");
                    }
                }
                File.WriteAllBytes(Path.Combine(destination,Marker),Encoding.ASCII.GetBytes(item.Digest));
            }
        }
        public void Remove(LanguagePack item) {
            if(!RootAvailable())throw new IOException("The language pack folder is unavailable.");
            var retired=Retired(item);var target=Target(item);
            if(!Attributes(retired).HasValue) {
                if(!Installed(item))throw new IOException("The language pack is not installed.");
                ValidateContents(target,item);
                Directory.Move(target,retired);
            }
            DeleteKnown(retired,item);
        }
        static void ValidateContents(string folder,LanguagePack item) {
            if(!Ordinary(folder,true))throw new IOException("The language pack folder is redirected.");
            var expected=new HashSet<string>(item.Members(),StringComparer.Ordinal) {Marker};
            foreach(string file in Directory.EnumerateFileSystemEntries(folder)) {
                string name=Path.GetFileName(file);
                if(name=="voices" && Ordinary(file,true) && Directory.EnumerateFileSystemEntries(file).All(
                    voice=>expected.Contains("voices/"+Path.GetFileName(voice)) && Ordinary(voice,false)))continue;
                if(!expected.Contains(name) || !Ordinary(file,false))throw new InvalidDataException("The language pack contains unexpected files.");
            }
        }
        static void DeleteKnown(string folder,LanguagePack item) {
            ValidateContents(folder,item);
            var voices=Path.Combine(folder,"voices");
            foreach(string voice in item.Voices) {
                string file=Path.Combine(voices,voice+".safetensors");
                if(Ordinary(file,false))File.Delete(file);
            }
            if(Directory.Exists(voices))Directory.Delete(voices);
            foreach(string member in item.Members().Where(name=>!name.Contains("/")))File.Delete(Path.Combine(folder,member));
            File.Delete(Path.Combine(folder,Marker));
            Directory.Delete(folder);
        }
    }
}

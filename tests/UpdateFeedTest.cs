using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;

namespace Daymark
{
    internal static class UpdateFeedTest
    {
        static void Expect(bool result,string name)
        {
            if(!result) throw new Exception("UpdateFeed: "+name);
        }

        static void Reject<T>(Action test,string name) where T:Exception
        {
            try { test(); }
            catch(T) { return; }
            throw new Exception("UpdateFeed accepted "+name);
        }

        static string Hash(byte[] data)
        {
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
        }

        static void Metadata()
        {
            var current=new Version(1,1,0,0);
            string hex=new string('a',64);
            const string url="https://github.com/jiangfengw/Daymark/releases/download/v1.10.0/Daymark.exe";
            var asset=new { name="Daymark.exe", state="uploaded", browser_download_url=url, digest="sha256:"+hex, size=200000 };
            Func<object[],string> encode=assets=>new JavaScriptSerializer().Serialize(
                new {draft=false, prerelease=false, tag_name="v1.10.0", assets=assets});
            string json=encode(new object[] {new { name="Daymark.zip" }, asset});
            var next=UpdateFeed.Parse(json,current);
            Expect(next.Version==new Version(1,10,0) && next.Size==200000 && next.Digest==hex,"valid stable asset");
            foreach(var tag in new[]{"v1.0.0","v1.1.0","v1.2","v1.2.0-beta","v01.2.0","v1.2.0.0","v1.2.0/path","v65535.0.0"})
                Expect(UpdateFeed.Parse(json.Replace("v1.10.0",tag),current)==null,tag);
            Expect(UpdateFeed.Parse(json,next.Version)==null,"same three-part version");
            Expect(UpdateFeed.Parse(json,new Version(1,10,0,0))==null,"same four-part version");
            Expect(UpdateFeed.Parse(json.Replace("\"draft\":false","\"draft\":true"),current)==null,"draft");
            Expect(UpdateFeed.Parse(json.Replace("\"prerelease\":false","\"prerelease\":true"),current)==null,"prerelease");
            foreach(var bad in new[]{json.Replace(hex,"xyz"),json.Replace("sha256:","md5:"),json.Replace("uploaded","new"),
                json.Replace("200000","-1"),json.Replace("200000","80000000"),json.Replace("github.com","other.test"),
                json.Replace("jiangfengw","other"),json.Replace("/download/v1.10.0/","/download/v1.3.0/"),
                encode(new object[0]),encode(new object[]{asset,asset})})
                Reject<InvalidDataException>(()=>UpdateFeed.Parse(bad,current),"invalid asset metadata");

            const string cdn="https://release-assets.githubusercontent.com/github-production-release-asset/1516852504/file?signature=sample";
            Expect(UpdateFeed.IsAssetRedirect(new Uri(cdn)),"GitHub HTTPS CDN");
            foreach(var bad in new[]{cdn.Replace("https:","http:"),cdn.Replace(".com/",".com.attacker.test/"),
                cdn.Replace(".com/",".com:444/"),cdn.Replace("https://","https://a@"),cdn.Replace("github-production-release-asset","private")})
                Expect(!UpdateFeed.IsAssetRedirect(new Uri(bad)),"blocked redirect");
            Reject<OperationCanceledException>(()=>UpdateFeed.Check(current,new CancellationToken(true)),"cancelled check");
            Reject<OperationCanceledException>(()=>UpdateFeed.Download(next,"unused",new CancellationToken(true)),"cancelled download");
        }

        static void Files(string folder)
        {
            Assembly self=typeof(UpdateFeedTest).Assembly;
            var version=self.GetName().Version;
            byte[] bytes=File.ReadAllBytes(self.Location);
            string digest=Hash(bytes);
            var release=new UpdateRelease(new Version(version.ToString(3)),digest,bytes.Length);
            string path=Path.Combine(folder,"Daymark.exe");
            Action<byte[],CancellationToken> save=(data,token)=>{
                using(var input=new MemoryStream(data)) UpdateFeed.Save(input,release,path,token);
            };
            save(bytes,CancellationToken.None);
            UpdateFeed.Verify(path,version,digest.ToUpperInvariant());
            Reject<IOException>(()=>save(bytes,CancellationToken.None),"overwrite");
            UpdateFeed.Verify(path,version,digest);
            Reject<InvalidDataException>(()=>UpdateFeed.Verify(path,new Version(90000,0,0),digest),"wrong version");
            File.Delete(path);
            Reject<OperationCanceledException>(()=>save(bytes,new CancellationToken(true)),"cancelled stream");
            Expect(!File.Exists(path),"cancelled file removal");
            Reject<InvalidDataException>(()=>save(new byte[bytes.Length-1],CancellationToken.None),"short stream");
            Reject<InvalidDataException>(()=>save(new byte[bytes.Length+1],CancellationToken.None),"oversized stream");
            bytes[bytes.Length-1]^=1;
            Reject<InvalidDataException>(()=>save(bytes,CancellationToken.None),"digest mismatch");
            Expect(!File.Exists(path),"corrupt file removal");
            string foreign=typeof(object).Assembly.Location;
            Reject<InvalidDataException>(()=>UpdateFeed.Verify(foreign,version,Hash(File.ReadAllBytes(foreign))),"foreign product");
        }

        static void Main()
        {
            Metadata();
            string folder=Path.Combine(Path.GetTempPath(),"Daymark-update-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try { Files(folder); }
            finally { Directory.Delete(folder,true); }
            Console.WriteLine("PASS Daymark updates: versions, metadata, redirects, bounded writes, cancellation, digest and product identity");
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Cache;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Daymark
{
    internal sealed class UpdateRelease
    {
        internal readonly Version Version;
        internal readonly string Digest;
        internal readonly long Size;

        internal UpdateRelease(Version version, string digest, long size)
        {
            Version=version; Digest=digest; Size=size;
        }
    }

    internal static class UpdateFeed
    {
        const string Latest="https://api.github.com/repos/jiangfengw/Daymark/releases/latest";
        const string AssetBase="https://github.com/jiangfengw/Daymark/releases/download/v";
        const int MetadataLimit=512*1024, BinaryLimit=64*1024*1024;

        static string AssetUrl(Version version)
        {
            return AssetBase+version.ToString(3)+"/Daymark.exe";
        }

        static bool IsDigest(string text)
        {
            if(text==null || text.Length!=64) return false;
            foreach(char ch in text) if(!Uri.IsHexDigit(ch)) return false;
            return true;
        }

        static object Field(Dictionary<string,object> obj,string name)
        {
            object result;
            return obj!=null && obj.TryGetValue(name,out result) ? result : null;
        }

        internal static UpdateRelease Parse(string json,Version current)
        {
            var serializer=new JavaScriptSerializer { MaxJsonLength=MetadataLimit, RecursionLimit=24 };
            var root=serializer.DeserializeObject(json) as Dictionary<string,object>;
            if(!Object.Equals(Field(root,"draft"),false) || !Object.Equals(Field(root,"prerelease"),false)) return null;
            var tag=Field(root,"tag_name") as string;
            Version version;
            if(String.IsNullOrEmpty(tag) || tag.Length>18 || tag[0]!='v' ||
               !Version.TryParse(tag.Substring(1),out version) || version.Build<0 || version.Revision>=0 ||
               version.Major>65534 || version.Minor>65534 || version.Build>65534 ||
               tag!="v"+version.ToString(3) || version<=current) return null;

            var entries=Field(root,"assets") as IList;
            UpdateRelease release=null;
            if(entries!=null) foreach(object entry in entries)
            {
                var asset=entry as Dictionary<string,object>;
                if(Field(asset,"name") as string!="Daymark.exe") continue;
                var digest=Field(asset,"digest") as string;
                object size=Field(asset,"size");
                if(release!=null || Field(asset,"state") as string!="uploaded" ||
                   Field(asset,"browser_download_url") as string!=AssetUrl(version) ||
                   !(size is int) || (int)size<=0 || (int)size>BinaryLimit ||
                   digest==null || !digest.StartsWith("sha256:",StringComparison.Ordinal) || !IsDigest(digest.Substring(7)))
                    throw new InvalidDataException("日序更新包的信息无效。");
                release=new UpdateRelease(version,digest.Substring(7),(int)size);
            }
            if(release==null) throw new InvalidDataException("此版本还没有可用的日序更新包。");
            return release;
        }

        // Only the fixed GitHub download URL may redirect to a release asset CDN.
        internal static bool IsAssetRedirect(Uri uri)
        {
            return uri!=null && uri.IsAbsoluteUri && uri.Scheme==Uri.UriSchemeHttps &&
                uri.IsDefaultPort && uri.UserInfo.Length==0 && uri.Fragment.Length==0 &&
                (uri.Host=="release-assets.githubusercontent.com" || uri.Host=="objects.githubusercontent.com") &&
                uri.AbsolutePath.StartsWith("/github-production-release-asset/",StringComparison.Ordinal);
        }

        static void Fetch(string address,int limit,bool binary,CancellationToken cancel,Action<Stream,CancellationToken> receive)
        {
            var uri=new Uri(address);
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                timeout.CancelAfter(binary?75000:15000);
                CancellationToken token=timeout.Token;
                for(int redirects=0; ; redirects++)
                {
                    token.ThrowIfCancellationRequested();
                    var request=WebRequest.CreateHttp(uri);
                    request.AllowAutoRedirect=false;
                    request.UserAgent="Daymark-Updater";
                    request.Accept=binary?"application/octet-stream":"application/vnd.github+json";
                    request.CachePolicy=new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
                    request.Timeout=request.ReadWriteTimeout=15000;
                    using(token.Register(request.Abort))
                    try
                    {
                        using(var response=(HttpWebResponse)request.GetResponse())
                        {
                            int code=(int)response.StatusCode;
                            if(binary && redirects<2 && (code==301 || code==302 || code==303 || code==307 || code==308))
                            {
                                Uri next;
                                if(!Uri.TryCreate(response.Headers["Location"],UriKind.Absolute,out next) || !IsAssetRedirect(next))
                                    throw new InvalidDataException("更新下载地址异常。");
                                uri=next;
                                continue;
                            }
                            if(code!=200 || response.ContentLength>limit)
                                throw new InvalidDataException("更新服务器返回了异常数据。");
                            using(var input=response.GetResponseStream()) receive(input,token);
                            return;
                        }
                    }
                    catch(WebException ex)
                    {
                        if(ex.Response!=null) ex.Response.Dispose();
                        cancel.ThrowIfCancellationRequested();
                        throw;
                    }
                }
            }
        }

        static long Copy(Stream input,Stream output,long limit,CancellationToken token)
        {
            byte[] buffer=new byte[32768];
            long total=0;
            while(true)
            {
                token.ThrowIfCancellationRequested();
                int n=input.Read(buffer,0,buffer.Length);
                if(n==0) return total;
                if((total+=n)>limit) throw new InvalidDataException("更新文件超出预期大小。");
                output.Write(buffer,0,n);
            }
        }

        internal static UpdateRelease Check(Version current,CancellationToken token)
        {
            using(var body=new MemoryStream())
            {
                Fetch(Latest,MetadataLimit,false,token,(stream,ct)=>Copy(stream,body,MetadataLimit,ct));
                token.ThrowIfCancellationRequested();
                return Parse(new UTF8Encoding(false,true).GetString(body.ToArray()),current);
            }
        }

        internal static void Download(UpdateRelease release,string destination,CancellationToken token)
        {
            if(release.Size<=0 || release.Size>BinaryLimit || !IsDigest(release.Digest))
                throw new InvalidDataException("更新包信息无效。");
            Fetch(AssetUrl(release.Version),(int)release.Size,true,token,
                (stream,ct)=>Save(stream,release,destination,ct));
        }

        internal static void Save(Stream stream,UpdateRelease release,string destination,CancellationToken token)
        {
            bool created=false;
            try
            {
                using(var file=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    created=true;
                    if(Copy(stream,file,release.Size,token)!=release.Size)
                        throw new InvalidDataException("更新文件下载不完整。");
                }
                Verify(destination,release.Version,release.Digest);
                token.ThrowIfCancellationRequested();
            }
            catch
            {
                if(created) File.Delete(destination);
                throw;
            }
        }

        internal static void Verify(string file,Version version,string digest)
        {
            using(var input=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var sha=SHA256.Create())
            {
                if(input.Length<=0 || input.Length>BinaryLimit || !IsDigest(digest) ||
                   !String.Equals(BitConverter.ToString(sha.ComputeHash(input)).Replace("-",""),digest,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("更新文件校验失败。");
                var info=FileVersionInfo.GetVersionInfo(file);
                if(info.ProductName!="Daymark" || info.ProductVersion!=version.ToString(3) ||
                   info.FileMajorPart!=version.Major || info.FileMinorPart!=version.Minor ||
                   info.FileBuildPart!=version.Build || info.FilePrivatePart!=0 || version.Revision>0)
                    throw new InvalidDataException("更新文件的产品名称或版本不匹配。");
            }
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace SmeltLauncher
{
    static partial class Checks
    {
        static async Task<bool> WaitForImage(CoverCache cache,string url)
        {
            for(int i=0;i<100;i++)
            {
                if(cache.Get(url)!=null)return true;
                await Task.Delay(20);
            }
            return false;
        }
        static async Task Covers(string root)
        {
            byte[] image;
            using(var sample=new Bitmap(16,16))
            using(var png=new MemoryStream())
            {
                sample.Save(png,ImageFormat.Png);
                image=png.ToArray();
            }
            string publicImage="https://covers.example/public",privateImage="https://covers.example/private";
            int requests=0;
            Func<HttpRequestMessage,HttpResponseMessage> serve = req=>
            {
                requests++;
                var r=new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(image)};
                r.Headers.CacheControl=new CacheControlHeaderValue{NoStore=req.RequestUri.AbsoluteUri==privateImage};
                return r;
            };
            using(var c=new CoverCache(root,new Transport(serve)))
            {
                Check(await WaitForImage(c,publicImage),"visible cover loads");
                Check(await WaitForImage(c,privateImage)&&Directory.GetFiles(root,"*.jpg").Length==1,"no-store cover stays out of disk cache");
            }
            using(var c=new CoverCache(root,new Transport(serve)))
                Check(await WaitForImage(c,publicImage)&&requests==2,"disk thumbnail reused across client sessions");
        }
    }
}

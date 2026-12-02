using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace SmeltLauncher
{
    static partial class Checks
    {
        sealed class InterruptedBody : MemoryStream
        {
            readonly CancellationTokenSource stop;
            bool sentPrefix;
            public InterruptedBody(byte[] bytes, CancellationTokenSource stop) : base(bytes) { this.stop=stop; }
            public override Task<int> ReadAsync(byte[] buffer, int index, int count, CancellationToken ct)
            {
                if (!sentPrefix)
                {
                    sentPrefix=true;
                    return base.ReadAsync(buffer,index,Math.Min(4,count),ct);
                }
                stop.Cancel();
                ct.ThrowIfCancellationRequested();
                return Task.FromResult(0);
            }
        }
        static async Task ResumeWithoutETag(string dir, bool withDate)
        {
            var game=Game();
            var modified=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
            string expected=null;
            if (!withDate)
            {
                using(var sha=System.Security.Cryptography.SHA256.Create())
                    expected=BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
            }
            bool didResume=false;
            using(var stop=new CancellationTokenSource())
            using(var http=new HttpClient(new Transport(req=>{
                bool resume=req.Headers.Range!=null;
                var response=Binary(resume?HttpStatusCode.PartialContent:HttpStatusCode.OK,resume?data.Skip(4).ToArray():data);
                response.Headers.ETag=null;
                if (!resume)
                {
                    response.Content.Dispose();
                    response.Content=new StreamContent(new InterruptedBody(data,stop));
                    response.Content.Headers.ContentLength=data.Length;
                    response.Content.Headers.ContentDisposition=new ContentDispositionHeaderValue("attachment"){FileName="game.exe"};
                }
                else
                {
                    didResume=req.Headers.Range.Ranges.Single().From==4 &&
                        (withDate?req.Headers.IfRange!=null&&req.Headers.IfRange.Date==modified:req.Headers.IfRange==null);
                    response.Content.Headers.ContentRange=new ContentRangeHeaderValue(4,data.Length-1,data.Length);
                }
                if(withDate){response.Content.Headers.LastModified=modified;response.Headers.Date=modified.AddHours(1);}
                return response;
            })))
            {
                var progress=new Progress<TransferProgress>();
                try{await Transfer.Fetch(http,start,game,dir,expected,progress,stop.Token);throw new Exception("download was not interrupted");}
                catch(OperationCanceledException){Check(new FileInfo(Path.Combine(dir,"transfer.part")).Length==4,"cancel in flight preserves written bytes");}
                var receipt=await Transfer.Fetch(http,start,game,dir,expected,progress,CancellationToken.None);
                Check(didResume&&File.ReadAllBytes(receipt.Temp).SequenceEqual(data),withDate?"Last-Modified resume":"digest-bound resume without HTTP validator");
                File.Delete(receipt.Temp);
            }
        }
    }
}

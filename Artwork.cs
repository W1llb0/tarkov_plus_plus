using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Only catalog IDs are used in CDN requests. Screenshots and OCR text stay local.
sealed class Artwork:IDisposable{
    [DllImport("webp.dll",CallingConvention=CallingConvention.Cdecl)]static extern int WebPGetInfo(byte[] bytes,nuint size,out int w,out int h);
    [DllImport("webp.dll",CallingConvention=CallingConvention.Cdecl)]static extern IntPtr WebPDecodeBGRAInto(byte[] bytes,nuint size,IntPtr output,nuint capacity,int stride);
    static readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(9),MaxResponseContentBufferSize=3_000_000};
    readonly Dictionary<string,Bitmap> images=new();
    readonly Queue<string> insertionOrder=new();
    readonly Dictionary<string,Task> loading=new();
    readonly Dictionary<string,DateTime> failures=new();
    readonly SemaphoreSlim slots=new(4);
    readonly CancellationTokenSource stop=new();
    public Action? Changed;
    public Bitmap? this[string id]=>images.GetValueOrDefault(id);
    static Bitmap Decode(byte[] bytes){
        if(WebPGetInfo(bytes,(nuint)bytes.Length,out var w,out var h)==0||w<1||h<1||(long)w*h>1600000)throw new InvalidDataException();
        var bitmap=new Bitmap(w,h,PixelFormat.Format32bppArgb);
        try{
            var b=bitmap.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try{
                if(WebPDecodeBGRAInto(bytes,(nuint)bytes.Length,b.Scan0,(nuint)(b.Stride*h),b.Stride)==IntPtr.Zero)throw new InvalidDataException();
            }finally{bitmap.UnlockBits(b);}
            return bitmap;
        }catch{bitmap.Dispose();throw;}
    }
    public Task Load(string id){
        if(stop.IsCancellationRequested||images.ContainsKey(id)||id.Length!=24||!id.All(Uri.IsHexDigit)||
           failures.GetValueOrDefault(id)>DateTime.UtcNow)return Task.CompletedTask;
        if(!loading.TryGetValue(id,out var job)){
            if(loading.Count>=16)return Task.CompletedTask;
            loading[id]=job=Fetch(id);
        }
        return job;
    }
    async Task Fetch(string id){
        await Task.Yield();
        await slots.WaitAsync();
        try{
            stop.Token.ThrowIfCancellationRequested();
            var bytes=await http.GetByteArrayAsync("https://assets.tarkov.dev/"+id+"-image.webp",stop.Token);
            var bmp=await Task.Run(()=>Decode(bytes),stop.Token);
            if(stop.IsCancellationRequested){bmp.Dispose();return;}
            if(images.Count>=48&&images.Remove(insertionOrder.Dequeue(),out var first))first.Dispose();
            insertionOrder.Enqueue(id);
            images[id]=bmp;
        }catch(Exception){failures[id]=DateTime.UtcNow.AddMinutes(2);}
        finally{loading.Remove(id);slots.Release();if(!stop.IsCancellationRequested)Changed?.Invoke();}
    }
    public void Dispose(){stop.Cancel();foreach(var img in images.Values)img.Dispose();images.Clear();}
}

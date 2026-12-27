using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Globalization;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;

static class Scan
{
    public static bool Available(string code)=>OcrEngine.IsLanguageSupported(new Language(code));
    public static async Task<MatchResult?> Read(Point cursor,string language,Catalog catalog){
        var engine=OcrEngine.TryCreateFromLanguage(new Language(language))??
            throw new InvalidOperationException("Установите компонент OCR для "+language+" в параметрах языка Windows.");
        var rect=Rectangle.Intersect(new Rectangle(cursor.X-770,cursor.Y-190,1540,380),Screen.FromPoint(cursor).Bounds);
        using var capture=new Bitmap(rect.Width,rect.Height);
        using(var g=Graphics.FromImage(capture))g.CopyFromScreen(rect.Location,Point.Empty,rect.Size);
        using var zoom=new Bitmap(capture,rect.Width*2,rect.Height*2);
        var bits=zoom.LockBits(new Rectangle(0,0,zoom.Width,zoom.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        byte[] pixels=new byte[bits.Stride*bits.Height];
        try{Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);}finally{zoom.UnlockBits(bits);}
        string? ambiguous=null;
        for(int pass=0;pass<2;pass++){
            if(pass==1){
                // Retry only failed reads, with light lettering on dark UI inverted.
                for(int n=0;n<pixels.Length;n+=4){
                    byte v=(byte)Math.Clamp((200-pixels[n+1])*3,0,255);
                    pixels[n]=pixels[n+1]=pixels[n+2]=v;
                }
            }
            using var image=SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(),BitmapPixelFormat.Bgra8,zoom.Width,zoom.Height,BitmapAlphaMode.Ignore);
            var lines=new List<Fragment>();
            foreach(var l in (await engine.RecognizeAsync(image)).Lines){
                var words=l.Words;
                for(int i=0;i<words.Count;){
                    var first=words[i].BoundingRect;
                    string text=words[i++].Text;
                    var last=first;
                    while(i<words.Count&&words[i].BoundingRect.Left-last.Right<Math.Max(34,first.Height*1.35)){
                        text+=" "+words[i].Text;
                        last=words[i++].BoundingRect;
                    }
                    lines.Add(new(text,first.Left/2+rect.Left-cursor.X,first.Top/2+rect.Top-cursor.Y,
                        last.Right/2+rect.Left-cursor.X,first.Height/2));
                }
            }
            var found=Fragment.Resolve(lines,catalog,out var uncertain);
            if(found!=null)return found;
            ambiguous??=uncertain;
        }
        if(ambiguous!=null)throw new InvalidOperationException($"«{ambiguous}» подходит нескольким предметам. Наведите на полное название или уточните в поиске.");
        return null;
    }
}

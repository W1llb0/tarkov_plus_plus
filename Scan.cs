using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Globalization;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;

static class Scan
{
    public static bool Available(string code)=>OcrEngine.IsLanguageSupported(new Language(code));
    public static async Task<Item?> Read(Point cursor,string language,Catalog catalog){
        var engine=OcrEngine.TryCreateFromLanguage(new Language(language))??
            throw new InvalidOperationException("Установите компонент OCR для "+language+" в параметрах языка Windows.");
        var rect=Rectangle.Intersect(new Rectangle(cursor.X-620,cursor.Y-150,1240,300),Screen.FromPoint(cursor).Bounds);
        using var capture=new Bitmap(rect.Width,rect.Height);
        using(var g=Graphics.FromImage(capture))g.CopyFromScreen(rect.Location,Point.Empty,rect.Size);
        using var zoom=new Bitmap(capture,rect.Width*2,rect.Height*2);
        var bits=zoom.LockBits(new Rectangle(0,0,zoom.Width,zoom.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        byte[] pixels=new byte[bits.Stride*bits.Height];
        try{Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);}finally{zoom.UnlockBits(bits);}
        using var image=SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(),BitmapPixelFormat.Bgra8,zoom.Width,zoom.Height,BitmapAlphaMode.Ignore);
        var lines=(await engine.RecognizeAsync(image)).Lines.Where(l=>l.Words.Count>0).Select(l=>{
            var first=l.Words.First().BoundingRect;
            var last=l.Words.Last().BoundingRect;
            var x=(cursor.X-rect.Left)*2;
            var y=(cursor.Y-rect.Top)*2;
            var dx=Math.Max(0,Math.Max(first.Left-x,x-last.Right))/2;
            var dy=Math.Abs(first.Top+first.Height/2-y)/2;
            return (l.Text,Distance:Math.Sqrt(dx*dx+dy*dy),first.Left,first.Top);
        }).ToArray();
        var hits=new List<(Item Item,double Score)>();
        for(int i=0;i<lines.Length;i++){
            var line=lines[i];
            if(line.Distance>115)continue;
            if(catalog.Identify(line.Text) is Item item)hits.Add((item,line.Distance));
            if(i+1<lines.Length && Math.Abs(line.Left-lines[i+1].Left)<70 && lines[i+1].Top-line.Top is >0 and <85 &&
               catalog.Identify(line.Text+" "+lines[i+1].Text) is Item wrapped)hits.Add((wrapped,line.Distance-5));
        }
        return hits.OrderBy(h=>h.Score).FirstOrDefault().Item;
    }
}

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

sealed record Release(Version Version,long Size,string Digest){
    public const string Repo="W1llb0/tarkov_plus_plus";
    public static readonly Version Current=Version.Parse(typeof(Release).Assembly.GetName().Version!.ToString(3));
    static readonly HttpClient Http=new(){Timeout=TimeSpan.FromSeconds(25)};
    static Release(){Http.DefaultRequestHeaders.UserAgent.ParseAdd("TarkovPlus/"+Current);}
    public static Release? Parse(JsonElement data,Version current){
        var tag=data.GetProperty("tag_name").GetString();
        if(data.GetProperty("draft").GetBoolean()||data.GetProperty("prerelease").GetBoolean()||
           tag==null||!tag.StartsWith('v')||!Version.TryParse(tag[1..],out var v)||v.Build<0||v.Revision>=0||v.ToString()!=tag[1..])
            throw new InvalidDataException("Некорректная версия релиза.");
        if(v<=current)return null;
        var file=data.GetProperty("assets").EnumerateArray().Single(a=>a.GetProperty("name").GetString()=="TarkovPlus.exe");
        var hash=file.GetProperty("digest").GetString();
        var size=file.GetProperty("size").GetInt64();
        if(hash==null||!hash.StartsWith("sha256:",StringComparison.Ordinal)||hash.Length!=71||
           !hash[7..].All(Uri.IsHexDigit)||size is <=0 or > 200_000_000)
            throw new InvalidDataException("Не удалось проверить данные EXE.");
        return new(v,size,hash[7..]);
    }
    public static async Task<Release?> Latest(CancellationToken ct){
        using var data=JsonDocument.Parse(await Http.GetByteArrayAsync($"https://api.github.com/repos/{Repo}/releases/latest",ct));
        return Parse(data.RootElement,Current);
    }
    public async Task<string> Download(IProgress<int> progress,CancellationToken cancel){
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        cts.CancelAfter(TimeSpan.FromMinutes(5));
        var ct=cts.Token;
        using var response=await Http.GetAsync($"https://github.com/{Repo}/releases/download/v{Version}/TarkovPlus.exe",HttpCompletionOption.ResponseHeadersRead,ct);
        response.EnsureSuccessStatusCode();
        await using var input=await response.Content.ReadAsStreamAsync(ct);
        return await Stage(input,Environment.ProcessPath!,progress,ct);
    }
    internal async Task<string> Stage(Stream input,string exe,IProgress<int>? progress,CancellationToken ct){
        var temp=exe+"."+Guid.NewGuid().ToString("N")+".download";
        try{
            await using var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true);
            using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer=new byte[81920];
            long total=0;int last=-1;
            while(true){
                var n=await input.ReadAsync(buffer,ct);
                if(n==0)break;
                total+=n;
                if(total>Size)throw new InvalidDataException("Неверный размер обновления.");
                sha.AppendData(buffer,0,n);
                await file.WriteAsync(buffer.AsMemory(0,n),ct);
                int percent=(int)(total*100/Size);
                if(percent!=last)progress?.Report(last=percent);
            }
            if(total!=Size||!Convert.ToHexString(sha.GetHashAndReset()).Equals(Digest,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Контрольная сумма обновления не совпадает.");
            file.Flush(true);
            return temp;
        }catch{File.Delete(temp);throw;}
    }
    internal static void Install(string exe,string temp,Action<string> launch){
        // Windows permits a running image to be renamed. Keep a versioned backup.
        var backup=exe+"."+Current+".bak";
        if(File.Exists(backup))backup+="."+Guid.NewGuid().ToString("N");
        File.Move(exe,backup);
        try{
            File.Move(temp,exe);
            try{launch(exe);}
            catch{File.Move(exe,temp);throw;}
        }catch{File.Move(backup,exe);throw;}
    }
    public static void Restart(string temp){
        Install(Environment.ProcessPath!,temp,exe=>{
            using var child=Process.Start(new ProcessStartInfo(exe,"--updated"){UseShellExecute=false})
                ??throw new IOException("Не удалось запустить обновление.");
        });
    }
}

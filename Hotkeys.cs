using System.Runtime.InteropServices;

// A message-only window remains alive across dashboard handle changes and minimization.
sealed class Hotkeys:NativeWindow,IDisposable{
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    public event Action<int>? Press;
    public const Keys Hud=Keys.Control|Keys.Shift|Keys.H;
    public const Keys Atlas=Keys.Control|Keys.Shift|Keys.M;
    public const Keys Grid=Keys.Control|Keys.Shift|Keys.F7;
    public Hotkeys()=>CreateHandle(new CreateParams{Parent=new IntPtr(-3)});
    public bool Register(int id,Keys data){
        uint mods=0x4000u|(data.HasFlag(Keys.Alt)?1u:0)|(data.HasFlag(Keys.Control)?2u:0)|(data.HasFlag(Keys.Shift)?4u:0);
        return RegisterHotKey(Handle,id,mods,(uint)(data&Keys.KeyCode));
    }
    public void Remove(int id)=>UnregisterHotKey(Handle,id);
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){Press?.Invoke((int)m.WParam);return;}
        base.WndProc(ref m);
    }
    public void Dispose(){Remove(1);Remove(2);Remove(3);Remove(4);DestroyHandle();}
}

using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Coast
{
    // Remember only a revocable session, bound to the Windows user and to the
    // exact server endpoint. Other platforms default to process-only login.
    internal static class WindowsSession
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        struct Blob { public int size; public IntPtr data; }

        [DllImport("crypt32.dll",CharSet=CharSet.Unicode)]
        static extern bool CryptProtectData(ref Blob plain,IntPtr description,ref Blob entropy,IntPtr reserved,
            IntPtr prompt,int flags,out Blob encrypted);
        [DllImport("crypt32.dll",CharSet=CharSet.Unicode)]
        static extern bool CryptUnprotectData(ref Blob encrypted,IntPtr description,ref Blob entropy,IntPtr reserved,
            IntPtr prompt,int flags,out Blob plain);
        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr pointer);

        static byte[] Transform(byte[] input,string server,bool protect)
        {
            if(input==null||input.Length==0||input.Length>4096)return null;
            byte[] salt=Encoding.UTF8.GetBytes(server);
            var source=GCHandle.Alloc(input,GCHandleType.Pinned);
            var extra=GCHandle.Alloc(salt,GCHandleType.Pinned);
            Blob result=default;
            try
            {
                var src=new Blob{size=input.Length,data=source.AddrOfPinnedObject()};
                var entropy=new Blob{size=salt.Length,data=extra.AddrOfPinnedObject()};
                const int noUI=1;
                bool ok=protect?
                    CryptProtectData(ref src,IntPtr.Zero,ref entropy,IntPtr.Zero,IntPtr.Zero,noUI,out result):
                    CryptUnprotectData(ref src,IntPtr.Zero,ref entropy,IntPtr.Zero,IntPtr.Zero,noUI,out result);
                if(!ok||result.data==IntPtr.Zero||result.size<=0||result.size>4096)return null;
                byte[] bytes=new byte[result.size];
                Marshal.Copy(result.data,bytes,0,bytes.Length);
                return bytes;
            }
            finally
            {
                if(result.data!=IntPtr.Zero)
                {
                    if(!protect&&result.size==32)Marshal.Copy(new byte[32],0,result.data,32);
                    LocalFree(result.data);
                }
                source.Free();
                extra.Free();
            }
        }
#else
        static byte[] Transform(byte[] input,string server,bool protect)=>null;
#endif
        public static string Seal(byte[] token,string server)
        {
            try
            {
                byte[] result=Transform(token,server,true);
                return result==null?null:Convert.ToBase64String(result);
            }
            catch(Exception){return null;}
        }
        public static byte[] Open(string saved,string server)
        {
            if(string.IsNullOrEmpty(saved)||saved.Length>6000)return null;
            try
            {
                var bytes=Transform(Convert.FromBase64String(saved),server,false);
                return bytes?.Length==32?bytes:null;
            }
            catch(Exception){return null;}
        }
    }
}
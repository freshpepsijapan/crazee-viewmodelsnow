using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

class PackSnow
{
    const int Size = 4096;
    static byte[] ReadRed(string dir, string map)
    {
        using (var b = new Bitmap(Path.Combine(dir, "Snow010A_4K-PNG_" + map + ".png")))
        {
            if (b.Width != Size || b.Height != Size) throw new InvalidDataException(map);
            var data = b.LockBits(new Rectangle(0,0,Size,Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            byte[] dst = new byte[Size*Size], row = new byte[Size*4];
            for (int y=0; y<Size; y++)
            {
                Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride), row, 0, row.Length);
                int start=(Size-1-y)*Size;
                for(int x=0;x<Size;x++) dst[start+x]=row[x*4+2];
            }
            b.UnlockBits(data);
            return dst;
        }
    }

    static int Limit(int x,int a,int b) { return x<a ? a : x>b ? b : x; }
    static int Ice565(int r)
    {
        return ((r*31+127)/255<<11) | (((r+6)*63+127)/255<<5) | ((r+12)*31+127)/255;
    }

    static void WriteLevel(BinaryWriter output,byte[] tone,byte[] alpha,int n)
    {
        int[] indices = new int[16];
        for (int y=0;y<n;y+=4)
        for (int x=0;x<n;x+=4)
        {
            int min=255,max=0,lo=255,hi=0;
            for(int j=0;j<16;j++)
            {
                int i=((y+(j>>2))%n)*n+(x+(j&3))%n;
                indices[j]=i;
                min=Math.Min(min,(int)alpha[i]); max=Math.Max(max,(int)alpha[i]);
                lo=Math.Min(lo,(int)tone[i]); hi=Math.Max(hi,(int)tone[i]);
            }
            int arange=Math.Max(1,max-min), crange=Math.Max(1,hi-lo);
            ulong bits=(uint)max | ((ulong)(uint)min<<8);
            uint rgb=0;
            for(int j=0;j<16;j++)
            {
                int i=indices[j];
                int a=((max-alpha[i])*7+arange/2)/arange;
                int c=((hi-tone[i])*3+crange/2)/crange;
                bits|=(ulong)(a==0?0:a==7?1:a+1)<<(16+3*j);
                rgb|=(uint)(c==0?0:c==3?1:c+1)<<(2*j);
            }
            output.Write(bits);
            output.Write((ushort)Ice565(hi));
            output.Write((ushort)Ice565(lo));
            output.Write(rgb);
        }
    }

    static byte[] Half(byte[] a, int n)
    {
        byte[] down=new byte[n*n/4];
        int j=0;
        for(int y=0;y<n;y+=2) for(int x=0;x<n;x+=2)
        {
            int i=y*n+x;
            down[j++]=(byte)((a[i]+a[i+1]+a[i+n]+a[i+n+1]+2)/4);
        }
        return down;
    }

    static void Main(string[] args)
    {
        var tone=ReadRed(args[0],"Color");
        var ao=ReadRed(args[0],"AmbientOcclusion");
        var rough=ReadRed(args[0],"Roughness");
        byte[] alpha=new byte[tone.Length];
        for(int i=0;i<tone.Length;i++)
        {
            int grain=rough[i]-182, valley=ao[i]-245, baseValue=tone[i]-223;
            alpha[i]=(byte)Limit(130+4*valley+2*baseValue+grain*3/4,0,184);
            tone[i]=(byte)Limit(201+baseValue+valley+grain/8,154,230);
        }
        using(var writer=new BinaryWriter(File.Create(args[1])))
        {
            for(int n=Size;n>0;n/=2)
            {
                WriteLevel(writer,tone,alpha,n);
                if(n==1)break;
                tone=Half(tone,n);
                alpha=Half(alpha,n);
            }
        }
    }
}

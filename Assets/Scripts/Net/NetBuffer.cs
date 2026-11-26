using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Overrun.Net
{
    [StructLayout(LayoutKind.Explicit)]
    struct FloatBits
    {
        [FieldOffset(0)] public float F;
        [FieldOffset(0)] public int I;
    }

    /// <summary>Little-endian binary writer over a reusable byte[] (no per-message allocations).</summary>
    public class NetWriter
    {
        public byte[] Buffer = new byte[1400];
        public int Length;

        public NetWriter Reset() { Length = 0; return this; }

        void Ensure(int n)
        {
            if (Length + n > Buffer.Length) System.Array.Resize(ref Buffer, System.Math.Max(Buffer.Length * 2, Length + n));
        }

        public void WriteByte(byte v) { Ensure(1); Buffer[Length++] = v; }
        public void WriteSByte(sbyte v) { WriteByte((byte)v); }
        public void WriteBool(bool v) { WriteByte(v ? (byte)1 : (byte)0); }

        public void WriteUShort(ushort v)
        {
            Ensure(2);
            Buffer[Length++] = (byte)v;
            Buffer[Length++] = (byte)(v >> 8);
        }

        public void WriteShort(short v) { WriteUShort((ushort)v); }

        public void WriteInt(int v)
        {
            Ensure(4);
            Buffer[Length++] = (byte)v;
            Buffer[Length++] = (byte)(v >> 8);
            Buffer[Length++] = (byte)(v >> 16);
            Buffer[Length++] = (byte)(v >> 24);
        }

        public void WriteFloat(float v)
        {
            FloatBits b = default(FloatBits);
            b.F = v;
            WriteInt(b.I);
        }

        public void WriteVector3(Vector3 v) { WriteFloat(v.x); WriteFloat(v.y); WriteFloat(v.z); }

        /// <summary>Position on the arena floor in centimetres (±327 m range).</summary>
        public void WriteCm(float v) { WriteShort((short)Mathf.Clamp(Mathf.RoundToInt(v * 100f), -32767, 32767)); }

        public void WriteString(string s, int maxChars = 32)
        {
            if (s == null) s = "";
            if (s.Length > maxChars) s = s.Substring(0, maxChars);
            byte[] bytes = Encoding.UTF8.GetBytes(s);
            int n = System.Math.Min(bytes.Length, 255);
            WriteByte((byte)n);
            Ensure(n);
            System.Buffer.BlockCopy(bytes, 0, Buffer, Length, n);
            Length += n;
        }

        public void WriteColor(Color c)
        {
            Color32 k = c;
            WriteByte(k.r); WriteByte(k.g); WriteByte(k.b);
        }

        /// <summary>0..1 in one byte.</summary>
        public void WriteUnit(float v) { WriteByte((byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255)); }
        /// <summary>Angle in degrees in two bytes.</summary>
        public void WriteAngle(float deg) { WriteUShort((ushort)Mathf.RoundToInt(Mathf.Repeat(deg, 360f) / 360f * 65535f)); }

        /// <summary>Rotation in 4 bytes: "smallest three" (2-bit index of the dropped component + 3 x 10 bits).</summary>
        public void WriteQuat(Quaternion q)
        {
            float ax = Mathf.Abs(q.x);
            float ay = Mathf.Abs(q.y);
            float az = Mathf.Abs(q.z);
            float aw = Mathf.Abs(q.w);
            int big = 0;
            float m = ax;
            if (ay > m) { big = 1; m = ay; }
            if (az > m) { big = 2; m = az; }
            if (aw > m) { big = 3; m = aw; }
            float a = 0f, b = 0f, c = 0f, lg = 0f;
            switch (big)
            {
                case 0: lg = q.x; a = q.y; b = q.z; c = q.w; break;
                case 1: lg = q.y; a = q.x; b = q.z; c = q.w; break;
                case 2: lg = q.z; a = q.x; b = q.y; c = q.w; break;
                default: lg = q.w; a = q.x; b = q.y; c = q.z; break;
            }
            if (lg < 0f) { a = -a; b = -b; c = -c; } // q and -q are the same rotation: keep the dropped one positive
            uint packed = ((uint)big << 30) | (Pack10(a) << 20) | (Pack10(b) << 10) | Pack10(c);
            WriteInt((int)packed);
        }

        const float QuatRange = 0.70710678f;

        static uint Pack10(float v)
        {
            return (uint)Mathf.Clamp(Mathf.RoundToInt((v / QuatRange * 0.5f + 0.5f) * 1023f), 0, 1023);
        }
    }

    /// <summary>Bounds-checked reader. Reading past the end returns zeros and sets Ok=false.</summary>
    public class NetReader
    {
        readonly byte[] d;
        readonly int len;
        int pos;
        public bool Ok = true;

        public NetReader(byte[] data, int length) { d = data; len = length; pos = 0; }

        public int Remaining => len - pos;

        bool Has(int n)
        {
            if (pos + n > len) { Ok = false; return false; }
            return true;
        }

        public byte ReadByte() { if (!Has(1)) return 0; return d[pos++]; }
        public sbyte ReadSByte() => (sbyte)ReadByte();
        public bool ReadBool() => ReadByte() != 0;

        public ushort ReadUShort()
        {
            if (!Has(2)) return 0;
            ushort v = (ushort)(d[pos] | (d[pos + 1] << 8));
            pos += 2;
            return v;
        }

        public short ReadShort() => (short)ReadUShort();

        public int ReadInt()
        {
            if (!Has(4)) return 0;
            int v = d[pos] | (d[pos + 1] << 8) | (d[pos + 2] << 16) | (d[pos + 3] << 24);
            pos += 4;
            return v;
        }

        public float ReadFloat()
        {
            FloatBits b = default(FloatBits);
            b.I = ReadInt();
            return b.F;
        }

        public Vector3 ReadVector3()
        {
            float x = ReadFloat();
            float y = ReadFloat();
            float z = ReadFloat();
            return new Vector3(x, y, z);
        }

        public float ReadCm() => ReadShort() / 100f;

        public string ReadString()
        {
            int n = ReadByte();
            if (!Has(n)) return "";
            string s = Encoding.UTF8.GetString(d, pos, n);
            pos += n;
            return s;
        }

        public Color ReadColor()
        {
            byte r = ReadByte();
            byte g = ReadByte();
            byte b = ReadByte();
            return new Color32(r, g, b, 255);
        }

        public float ReadUnit() => ReadByte() / 255f;
        public float ReadAngle() => ReadUShort() / 65535f * 360f;

        public Quaternion ReadQuat()
        {
            uint packed = (uint)ReadInt();
            int big = (int)(packed >> 30);
            float a = Unpack10((packed >> 20) & 1023u);
            float b = Unpack10((packed >> 10) & 1023u);
            float c = Unpack10(packed & 1023u);
            float lg = Mathf.Sqrt(Mathf.Max(0f, 1f - a * a - b * b - c * c));
            Quaternion q = Quaternion.identity;
            switch (big)
            {
                case 0: q = new Quaternion(lg, a, b, c); break;
                case 1: q = new Quaternion(a, lg, b, c); break;
                case 2: q = new Quaternion(a, b, lg, c); break;
                default: q = new Quaternion(a, b, c, lg); break;
            }
            float n = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (n < 1e-4f) return Quaternion.identity;
            return new Quaternion(q.x / n, q.y / n, q.z / n, q.w / n);
        }

        static float Unpack10(uint u)
        {
            return (u / 1023f - 0.5f) * 2f * 0.70710678f;
        }
    }
}

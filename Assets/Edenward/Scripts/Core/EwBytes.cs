// Edenward - byte packing helpers for the save record and, later, network payloads.
//
// UdonSharp checks every numeric cast and throws on overflow, so each cast below
// is masked into range first. All multi-byte values are little-endian.

public static class EwBytes
{
    // ---- unsigned 8, 16 and 24 bit values, carried in an int ----

    public static void PutU8(byte[] b, int pos, int v)
    {
        b[pos] = (byte)(v & 0xFF);
    }

    public static int GetU8(byte[] b, int pos)
    {
        return b[pos];
    }

    public static void PutU16(byte[] b, int pos, int v)
    {
        b[pos] = (byte)(v & 0xFF);
        b[pos + 1] = (byte)((v >> 8) & 0xFF);
    }

    public static int GetU16(byte[] b, int pos)
    {
        int lo = b[pos];
        int hi = b[pos + 1];
        return lo | (hi << 8);
    }

    public static void PutU24(byte[] b, int pos, int v)
    {
        b[pos] = (byte)(v & 0xFF);
        b[pos + 1] = (byte)((v >> 8) & 0xFF);
        b[pos + 2] = (byte)((v >> 16) & 0xFF);
    }

    public static int GetU24(byte[] b, int pos)
    {
        int b0 = b[pos];
        int b1 = b[pos + 1];
        int b2 = b[pos + 2];
        return b0 | (b1 << 8) | (b2 << 16);
    }

    // ---- 32 bit values ----

    public static void PutI32(byte[] b, int pos, int v)
    {
        b[pos] = (byte)(v & 0xFF);
        b[pos + 1] = (byte)((v >> 8) & 0xFF);
        b[pos + 2] = (byte)((v >> 16) & 0xFF);
        b[pos + 3] = (byte)((v >> 24) & 0xFF);
    }

    public static int GetI32(byte[] b, int pos)
    {
        int b0 = b[pos];
        int b1 = b[pos + 1];
        int b2 = b[pos + 2];
        int b3 = b[pos + 3];
        return b0 | (b1 << 8) | (b2 << 16) | (b3 << 24);
    }

    public static void PutU32(byte[] b, int pos, uint v)
    {
        b[pos] = (byte)(v & 0xFFu);
        b[pos + 1] = (byte)((v >> 8) & 0xFFu);
        b[pos + 2] = (byte)((v >> 16) & 0xFFu);
        b[pos + 3] = (byte)((v >> 24) & 0xFFu);
    }

    public static uint GetU32(byte[] b, int pos)
    {
        uint b0 = b[pos];
        uint b1 = b[pos + 1];
        uint b2 = b[pos + 2];
        uint b3 = b[pos + 3];
        return b0 | (b1 << 8) | (b2 << 16) | (b3 << 24);
    }

    // ---- single bits, counted from the byte at pos ----

    public static bool GetBit(byte[] b, int pos, int bit)
    {
        int cur = b[pos + (bit >> 3)];
        return ((cur >> (bit & 7)) & 1) != 0;
    }

    public static void SetBit(byte[] b, int pos, int bit, bool on)
    {
        int i = pos + (bit >> 3);
        int mask = 1 << (bit & 7);
        int cur = b[i];
        if (on)
        {
            cur = cur | mask;
        }
        else
        {
            cur = cur & (0xFF ^ mask);
        }
        b[i] = (byte)(cur & 0xFF);
    }

    // ---- small packed fields: `width` bits at bit offset `bitPos`, width 1 to 8 ----

    public static int GetBits(byte[] b, int pos, int bitPos, int width)
    {
        int v = 0;
        for (int i = 0; i < width; i++)
        {
            if (GetBit(b, pos, bitPos + i))
            {
                v = v | (1 << i);
            }
        }
        return v;
    }

    public static void SetBits(byte[] b, int pos, int bitPos, int width, int v)
    {
        for (int i = 0; i < width; i++)
        {
            SetBit(b, pos, bitPos + i, ((v >> i) & 1) != 0);
        }
    }

    // ---- ranges ----

    public static bool RangeEquals(byte[] a, int aPos, byte[] b, int bPos, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (a[aPos + i] != b[bPos + i])
            {
                return false;
            }
        }
        return true;
    }

    public static void Clear(byte[] b, int pos, int count)
    {
        for (int i = 0; i < count; i++)
        {
            b[pos + i] = 0;
        }
    }

    public static byte[] Copy(byte[] src)
    {
        byte[] dst = new byte[src.Length];
        System.Array.Copy(src, 0, dst, 0, src.Length);
        return dst;
    }

    // Lower-case hex, for logs and the debug panel.
    public static string ToHex(byte[] b, int pos, int count)
    {
        string digits = "0123456789abcdef";
        string s = "";
        for (int i = 0; i < count; i++)
        {
            int v = b[pos + i];
            s = s + digits.Substring((v >> 4) & 15, 1) + digits.Substring(v & 15, 1);
        }
        return s;
    }
}

// Edenward - SipHash-2-4 with a 128-bit tag. First candidate for the save seal.
//
// Why this hash: it is a real keyed hash (a MAC), and it needs only 64-bit adds,
// shifts and XORs, which are cheap in Udon. EwSelfTest checks it against the
// published vectors and measures what one seal costs.
//
// The state is a ulong[4], so a caller can hash a record over several frames:
//   ulong[] st = EwSipHash.Begin(k0, k1);
//   EwSipHash.Blocks(st, data, pos, blockCount);      // any number of calls
//   EwSipHash.Finish(st, data, tailPos, tailLength, totalLength, output, outPos);

public static class EwSipHash
{
    public static ulong[] Begin(ulong k0, ulong k1)
    {
        ulong[] st = new ulong[4];
        st[0] = k0 ^ 0x736f6d6570736575UL;
        st[1] = k1 ^ 0x646f72616e646f6dUL ^ 0xeeUL;   // 0xee selects the 128-bit variant
        st[2] = k0 ^ 0x6c7967656e657261UL;
        st[3] = k1 ^ 0x7465646279746573UL;
        return st;
    }

    // Absorbs `blocks` whole 8-byte blocks starting at data[pos].
    public static void Blocks(ulong[] st, byte[] data, int pos, int blocks)
    {
        ulong v0 = st[0];
        ulong v1 = st[1];
        ulong v2 = st[2];
        ulong v3 = st[3];
        ulong m;

        for (int i = 0; i < blocks; i++)
        {
            m = (ulong)data[pos]
                | ((ulong)data[pos + 1] << 8)
                | ((ulong)data[pos + 2] << 16)
                | ((ulong)data[pos + 3] << 24)
                | ((ulong)data[pos + 4] << 32)
                | ((ulong)data[pos + 5] << 40)
                | ((ulong)data[pos + 6] << 48)
                | ((ulong)data[pos + 7] << 56);
            pos = pos + 8;

            v3 = v3 ^ m;

            // two rounds, written out so Udon runs no inner loop
            v0 = v0 + v1; v1 = (v1 << 13) | (v1 >> 51); v1 = v1 ^ v0; v0 = (v0 << 32) | (v0 >> 32);
            v2 = v2 + v3; v3 = (v3 << 16) | (v3 >> 48); v3 = v3 ^ v2;
            v0 = v0 + v3; v3 = (v3 << 21) | (v3 >> 43); v3 = v3 ^ v0;
            v2 = v2 + v1; v1 = (v1 << 17) | (v1 >> 47); v1 = v1 ^ v2; v2 = (v2 << 32) | (v2 >> 32);

            v0 = v0 + v1; v1 = (v1 << 13) | (v1 >> 51); v1 = v1 ^ v0; v0 = (v0 << 32) | (v0 >> 32);
            v2 = v2 + v3; v3 = (v3 << 16) | (v3 >> 48); v3 = v3 ^ v2;
            v0 = v0 + v3; v3 = (v3 << 21) | (v3 >> 43); v3 = v3 ^ v0;
            v2 = v2 + v1; v1 = (v1 << 17) | (v1 >> 47); v1 = v1 ^ v2; v2 = (v2 << 32) | (v2 >> 32);

            v0 = v0 ^ m;
        }

        st[0] = v0;
        st[1] = v1;
        st[2] = v2;
        st[3] = v3;
    }

    // Runs `count` rounds on the state.
    public static void Rounds(ulong[] st, int count)
    {
        ulong v0 = st[0];
        ulong v1 = st[1];
        ulong v2 = st[2];
        ulong v3 = st[3];

        for (int i = 0; i < count; i++)
        {
            v0 = v0 + v1; v1 = (v1 << 13) | (v1 >> 51); v1 = v1 ^ v0; v0 = (v0 << 32) | (v0 >> 32);
            v2 = v2 + v3; v3 = (v3 << 16) | (v3 >> 48); v3 = v3 ^ v2;
            v0 = v0 + v3; v3 = (v3 << 21) | (v3 >> 43); v3 = v3 ^ v0;
            v2 = v2 + v1; v1 = (v1 << 17) | (v1 >> 47); v1 = v1 ^ v2; v2 = (v2 << 32) | (v2 >> 32);
        }

        st[0] = v0;
        st[1] = v1;
        st[2] = v2;
        st[3] = v3;
    }

    // Absorbs the last 0 to 7 bytes at data[tailPos], then writes the 16-byte tag to output[outPos].
    // totalLength is the length of the whole message, tail included.
    public static void Finish(ulong[] st, byte[] data, int tailPos, int tailLength, int totalLength, byte[] output, int outPos)
    {
        ulong last = ((ulong)(totalLength & 0xFF)) << 56;
        for (int i = 0; i < tailLength; i++)
        {
            last = last | (((ulong)data[tailPos + i]) << (8 * i));
        }

        st[3] = st[3] ^ last;
        Rounds(st, 2);
        st[0] = st[0] ^ last;

        st[2] = st[2] ^ 0xeeUL;
        Rounds(st, 4);
        Store64(output, outPos, st[0] ^ st[1] ^ st[2] ^ st[3]);

        st[1] = st[1] ^ 0xddUL;
        Rounds(st, 4);
        Store64(output, outPos + 8, st[0] ^ st[1] ^ st[2] ^ st[3]);
    }

    // Hashes data[pos .. pos + length) in one call and writes 16 bytes to output[outPos].
    public static void Hash128(byte[] data, int pos, int length, ulong k0, ulong k1, byte[] output, int outPos)
    {
        ulong[] st = Begin(k0, k1);
        int blocks = length / 8;
        Blocks(st, data, pos, blocks);
        Finish(st, data, pos + blocks * 8, length - blocks * 8, length, output, outPos);
    }

    private static void Store64(byte[] output, int pos, ulong x)
    {
        for (int i = 0; i < 8; i++)
        {
            output[pos + i] = (byte)((x >> (8 * i)) & 0xFFUL);
        }
    }
}

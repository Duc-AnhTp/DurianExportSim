namespace Game.Core
{
    // FNV-1a + xorshift32: cùng chuỗi seed cho cùng kết quả trên mọi nền tảng
    public sealed class DeterministicRandom
    {
        uint _s;

        public DeterministicRandom(string seed)
        {
            uint h = ComputeFnv1a(seed ?? "");
            _s = h == 0 ? 1u : h;
        }

        public static uint ComputeFnv1a(string text)
        {
            uint h = 2166136261;
            foreach (char c in text)
                h = unchecked((h ^ c) * 16777619);
            return h;
        }

        public double Next()
        {
            _s ^= _s << 13;
            _s ^= _s >> 17;
            _s ^= _s << 5;
            return _s / 4294967296.0;
        }
    }
}

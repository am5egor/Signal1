namespace Signal
{
    // Тот же xorshift, что и в C++ версии: город строится из одного зерна.
    public static class Rng
    {
        public static uint S = 2077u * 7919u;
        public static uint Next() { S ^= S << 13; S ^= S >> 17; S ^= S << 5; return S; }
        public static float F() { return (Next() & 0xFFFFFF) / 16777216f; }
        public static float R(float a, float b) { return a + (b - a) * F(); }
        public static int I(int a, int b) { return a + (int)(Next() % (uint)(b - a + 1)); }
    }
}

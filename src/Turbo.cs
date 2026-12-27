using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Turbo do processador = PERFBOOSTMODE do plano de energia ativo (0 desligado, 2 agressivo),
// com PROCFREQMAX (MHz) como teto. Nao pede administrador.
static class Turbo
{
    static readonly Guid Sub = new Guid("54533251-82be-4824-96c1-47b60b740d00"), Modo = new Guid("be337238-0d82-4146-a960-4f3749d470c7"),
        FreqMax = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e100"), Min = new Guid("893dee8e-2bef-41e0-89c6-b55d0929964c");
    public const int Minimo = 12, Base = 25, Maximo = 49, Quente = 27;   // decimos de GHz (i9-11900H); acima de Quente esquenta em render
    [DllImport("powrprof")] static extern uint PowerGetActiveScheme(IntPtr raiz, out IntPtr plano);
    [DllImport("powrprof")] static extern uint PowerSetActiveScheme(IntPtr raiz, ref Guid plano);
    [DllImport("powrprof")] static extern uint PowerReadACValueIndex(IntPtr raiz, ref Guid plano, ref Guid sub, ref Guid cfg, out uint v);
    [DllImport("powrprof")] static extern uint PowerReadDCValueIndex(IntPtr raiz, ref Guid plano, ref Guid sub, ref Guid cfg, out uint v);
    [DllImport("powrprof")] static extern uint PowerWriteACValueIndex(IntPtr raiz, ref Guid plano, ref Guid sub, ref Guid cfg, uint v);
    [DllImport("powrprof")] static extern uint PowerWriteDCValueIndex(IntPtr raiz, ref Guid plano, ref Guid sub, ref Guid cfg, uint v);
    [DllImport("kernel32")] static extern IntPtr LocalFree(IntPtr p);

    static bool Plano(out Guid g)
    {
        IntPtr p; g = Guid.Empty;
        if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return false;
        g = (Guid)Marshal.PtrToStructure(p, typeof(Guid)); LocalFree(p); return true;
    }

    static bool Gravar(ref Guid g, Guid cfg, uint v)
    {
        Guid s = Sub;
        return PowerWriteACValueIndex(IntPtr.Zero, ref g, ref s, ref cfg, v) == 0 && PowerWriteDCValueIndex(IntPtr.Zero, ref g, ref s, ref cfg, v) == 0;
    }
    static bool Valor(ref Guid g, Guid cfg, out uint v)
    {
        Guid s = Sub;
        return (SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline
            ? PowerReadDCValueIndex(IntPtr.Zero, ref g, ref s, ref cfg, out v) : PowerReadACValueIndex(IntPtr.Zero, ref g, ref s, ref cfg, out v)) == 0;
    }

    // true ligado, false desligado, null sem leitura. Vale o valor da fonte em uso (tomada ou bateria).
    // mhz = limite de frequencia do plano: 0 sem limite, -1 sem leitura.
    public static bool? Ler(out int mhz)
    {
        Guid g; uint v, f; mhz = -1;
        if (!Plano(out g)) return null;
        if (Valor(ref g, FreqMax, out f)) mhz = (int)f;
        return Valor(ref g, Modo, out v) ? v != 0 : (bool?)null;
    }

    // O Alto desempenho usa "estado minimo do processador" = 100% na tomada, e esse minimo vence um teto abaixo da base.
    // Com teto baixo o minimo vai a 5%; o original fica em arquivo (um por plano) e volta quando o teto deixa de ser baixo.
    static bool Minimos(ref Guid g, bool baixo)
    {
        string arq = Path.Combine(Path.GetDirectoryName(Arquivo), Prefixo + "minimo-" + g + ".txt"); Guid s = Sub, c = Min; uint a, b;
        try
        {
            bool salvo = File.Exists(arq);
            if (baixo)
            {
                if (!salvo)
                {
                    if (PowerReadACValueIndex(IntPtr.Zero, ref g, ref s, ref c, out a) != 0 || PowerReadDCValueIndex(IntPtr.Zero, ref g, ref s, ref c, out b) != 0) return false;
                    Directory.CreateDirectory(Path.GetDirectoryName(arq)); File.WriteAllText(arq, a + " " + b);
                }
                return Gravar(ref g, Min, 5);
            }
            if (!salvo) return true;
            string[] p = File.ReadAllText(arq).Split(' ');
            if (PowerWriteACValueIndex(IntPtr.Zero, ref g, ref s, ref c, uint.Parse(p[0])) != 0 || PowerWriteDCValueIndex(IntPtr.Zero, ref g, ref s, ref c, uint.Parse(p[1])) != 0) return false;
            File.Delete(arq); return true;
        }
        catch { return false; }
    }

    // Grava modo e teto (MHz), em tomada e bateria, e reaplica o plano. O teto entra antes de ligar: o turbo nunca fica solto.
    public static bool Aplicar(bool ligado, int mhz)
    {
        Guid g; int lido;
        return Plano(out g) && Minimos(ref g, !ligado && mhz < Base * 100) && Gravar(ref g, FreqMax, (uint)mhz) && Gravar(ref g, Modo, ligado ? 2u : 0u)
            && PowerSetActiveScheme(IntPtr.Zero, ref g) == 0 && Ler(out lido) == ligado && lido == mhz;
    }

    // Teto que vale de fato: sem turbo, nada passa da base.
    public static int Efetivo(bool ligado, int mhz) { return ligado || mhz < 0 ? mhz : mhz == 0 || mhz > Base * 100 ? Base * 100 : mhz; }
    public static string Ghz(double mhz, string f) { return (mhz / 1000).ToString(f, new CultureInfo("pt-BR")) + " GHz"; }
    public static string Texto(bool? t, int mhz)
    {
        if (t == null) return "Turbo da CPU: --";
        int e = Efetivo(t.Value, mhz);
        return "Turbo " + (t.Value ? "ligado" : "desligado") + " (" + (e > 0 ? "até " + Ghz(e, "0.0##") : e == 0 ? "sem limite" : "limite desconhecido") + ")";
    }

    // Os dois valores dos sliders, em decimos de GHz.
#if PREVIA
    const string Prefixo = "previa-", Nome = "velocidades-previa.txt";
#else
    const string Prefixo = "", Nome = "velocidades.txt";
#endif
    static string Arquivo { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ControleCoolers", Nome); } }
    public static void Carregar(out int padrao, out int turbo)
    {
        padrao = Base; turbo = 27; int a, b;
        try
        {
            string[] p = File.ReadAllText(Arquivo).Split(' ');
            if (int.TryParse(p[0], out a) && int.TryParse(p[1], out b) && a >= Minimo && a <= Base && b >= Base && b <= Maximo) { padrao = a; turbo = b; }
        }
        catch { }
    }
    public static void Salvar(int padrao, int turbo)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)); File.WriteAllText(Arquivo, padrao + " " + turbo); } catch { }
    }
}

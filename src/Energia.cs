using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

public class LeituraEnergia
{
    public double Mhz = -1;   // velocidade real media da CPU
    public double Cpu = -1, Ram = -1, Gpu = -1;  // W medidos; -1 = indisponivel
    public double Bateria;                       // W medidos: > 0 carregando, < 0 descarregando
    public bool BateriaOk, NaTomada;
    public double Resto = -1;                    // W de tela, SSD, placa etc., aprendido na bateria
    public double Restante, Cheia;               // Wh na bateria agora e quando cheia
    public double Partes { get { return Math.Max(0, Cpu) + Math.Max(0, Ram) + Math.Max(0, Gpu); } }

    // Na bateria o total e medido. Na tomada nao ha sensor: soma o que e medido com o resto aprendido.
    public bool Medido { get { return !NaTomada && BateriaOk && Bateria < 0; } }
    public bool SoMinimo { get { return !Medido && Resto < 0; } }
    public double Consumo { get { return Medido ? -Bateria : Partes + Math.Max(0, Resto); } }
    public double Entrada { get { return NaTomada ? Math.Max(0, Consumo + (BateriaOk ? Bateria : 0)) : 0; } }
}

// Tempos da bateria. Usa medias de ~30 s para o numero nao pular a cada segundo.
public class TemposBateria
{
    double carga, consumo; bool tomada, tem;
    static double Suave(double m, double v) { return m <= 0 ? v : m + (v - m) / 30; }
    public static string Horas(double h)
    {
        if (h > 48) return "mais de 48 h";
        int m = (int)Math.Round(h * 60);
        if (m < 1) return "menos de 1 min";
        return m < 60 ? m + " min" : (m / 60) + " h" + (m % 60 > 0 ? " " + (m % 60) + " min" : "");
    }
    // Chamar 1 vez por segundo.
    public string Texto(LeituraEnergia l)
    {
        if (!l.BateriaOk || l.Cheia <= 0) return "";
        if (!tem || tomada != l.NaTomada) { carga = consumo = 0; tomada = l.NaTomada; tem = true; }
        bool carregando = l.NaTomada && l.Bateria > 0.5;
        carga = carregando ? Suave(carga, l.Bateria) : 0;
        bool sabe = (l.Medido || !l.SoMinimo && l.Cpu >= 0) && l.Consumo > 0.5;   // nunca prometer autonomia so com o minimo
        if (sabe) consumo = Suave(consumo, l.Consumo);
        string dura = sabe ? Horas(l.Restante / consumo) : null;
        if (!l.NaTomada) return dura == null ? "Calculando a autonomia..." : "Bateria dura ≈ " + dura + " neste consumo";
        double falta = l.Cheia - l.Restante;
        string s = carregando && falta > 0 ? "Cheia em ≈ " + Horas(falta / carga) : falta <= l.Cheia * 0.01 ? "Bateria cheia" : "Não está carregando";
        return s + (dura == null ? "" : " · Fora da tomada dura ≈ " + dura);
    }
}

// Aprende o "resto" em janelas de 30 s na bateria.
public class Calibrador
{
    public double Resto = -1;
    double soma; int n, espera = 10;
    // Chamar 1 vez por segundo; devolve true quando ha valor novo.
    public bool Amostra(LeituraEnergia l)
    {
        if (!l.Medido || l.Cpu < 0) { soma = 0; n = 0; espera = 10; return false; }
        if (espera > 0) { espera--; return false; }  // o medidor da bateria demora a assentar ao tirar da tomada
        soma += -l.Bateria - l.Partes;
        if (++n < 30) return false;
        double v = soma / n; soma = 0; n = 0;
        if (v < 1 || v > 60) return false;
        Resto = Resto < 0 ? v : Resto * 0.7 + v * 0.3;
        return true;
    }
}

public class MedidorEnergia
{
    [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhOpenQuery(string s, IntPtr u, out IntPtr q);
    [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr q, string p, IntPtr u, out IntPtr c);
    [DllImport("pdh")] static extern uint PdhCollectQueryData(IntPtr q);
    [StructLayout(LayoutKind.Explicit)] struct Valor { [FieldOffset(0)] public uint Status; [FieldOffset(8)] public double D; }
    [DllImport("pdh")] static extern uint PdhGetFormattedCounterValue(IntPtr c, uint f, IntPtr t, out Valor v);
    [DllImport("powrprof")] static extern uint CallNtPowerInformation(int n, IntPtr i, int il, byte[] o, int ol);
    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr h);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr h, out uint mw);

    IntPtr consulta, cPkg, cRam, cFreq, gpu; double nominal; bool temGpu;
    readonly Calibrador cal = new Calibrador();
    static string Arquivo { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ControleCoolers", "calibragem.txt"); } }

    public MedidorEnergia()
    {
        if (PdhOpenQuery(null, IntPtr.Zero, out consulta) == 0)
        {
            if (PdhAddEnglishCounter(consulta, @"\Energy Meter(RAPL_Package0_PKG)\Power", IntPtr.Zero, out cPkg) != 0) cPkg = IntPtr.Zero;
            if (PdhAddEnglishCounter(consulta, @"\Energy Meter(RAPL_Package0_DRAM)\Power", IntPtr.Zero, out cRam) != 0) cRam = IntPtr.Zero;
            // Velocidade real media = % de desempenho x frequencia nominal.
            if (PdhAddEnglishCounter(consulta, @"\Processor Information(_Total)\% Processor Performance", IntPtr.Zero, out cFreq) != 0) cFreq = IntPtr.Zero;
            try { nominal = Convert.ToDouble(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", 0)); } catch { }
            PdhCollectQueryData(consulta);
        }
        try { temGpu = nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out gpu) == 0; } catch { temGpu = false; }
        double v;
        try { if (double.TryParse(File.ReadAllText(Arquivo), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 1 && v <= 60) cal.Resto = v; } catch { }
    }

    static double Watts(IntPtr c)
    {
        Valor v;
        if (c == IntPtr.Zero || PdhGetFormattedCounterValue(c, 0x200, IntPtr.Zero, out v) != 0 || v.Status > 1) return -1;
        return v.D / 1000.0;  // o contador vem em mW
    }

    public LeituraEnergia Ler()
    {
        var l = new LeituraEnergia();
        if (consulta != IntPtr.Zero && PdhCollectQueryData(consulta) == 0) { l.Cpu = Watts(cPkg); l.Ram = Watts(cRam); if (l.Ram <= 0) l.Ram = -1;
            Valor v; if (nominal > 0 && cFreq != IntPtr.Zero && PdhGetFormattedCounterValue(cFreq, 0x8200, IntPtr.Zero, out v) == 0 && v.Status <= 1) l.Mhz = v.D * nominal / 100; }  // varios Intel informam RAM = 0
        uint mw; if (temGpu && nvmlDeviceGetPowerUsage(gpu, out mw) == 0) l.Gpu = mw / 1000.0;
        var b = new byte[32];  // SYSTEM_BATTERY_STATE: AcOnLine, BatteryPresent, ... Rate em 16
        if (CallNtPowerInformation(5, IntPtr.Zero, 0, b, b.Length) == 0)
        {
            l.NaTomada = b[0] != 0;
            int r = BitConverter.ToInt32(b, 16);
            if (b[1] != 0) { l.Cheia = BitConverter.ToUInt32(b, 8) / 1000.0; l.Restante = Math.Min(l.Cheia, BitConverter.ToUInt32(b, 12) / 1000.0); }
            if (b[1] != 0 && r != int.MinValue) { l.BateriaOk = true; l.Bateria = r / 1000.0; }
        }
        if (cal.Amostra(l)) try { Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)); File.WriteAllText(Arquivo, cal.Resto.ToString("F2", CultureInfo.InvariantCulture)); } catch { }
        l.Resto = cal.Resto;
        return l;
    }
}

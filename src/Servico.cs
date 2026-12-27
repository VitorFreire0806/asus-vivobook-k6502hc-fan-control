using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using Microsoft.Win32;

// Usa a DLL assinada da ASUS que ja vem no driver "ASUS System Control Interface".
class HardwareAsus : IHardware
{
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibrary(string p);
    const string D = "AsusWinIO64.dll";
    [DllImport(D)] static extern void InitializeWinIo();
    [DllImport(D)] static extern int HealthyTable_FanCounts();
    [DllImport(D)] static extern void HealthyTable_SetFanIndex(byte i);
    [DllImport(D)] static extern int HealthyTable_FanRPM();
    [DllImport(D)] static extern void HealthyTable_SetFanTestMode(byte m);
    [DllImport(D)] static extern void HealthyTable_SetFanPwmDuty(short d);
    [DllImport(D)] static extern ulong Thermal_Read_Cpu_Temperature();
    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr h);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr h, int sensor, out uint t);

    IntPtr gpu; bool temGpu;

    public HardwareAsus()
    {
        string img = null;
        using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\ASUSSystemAnalysis"))
            if (k != null) img = k.GetValue("ImagePath") as string;
        if (img == null) throw new Exception("Serviço ASUSSystemAnalysis não encontrado (instale o MyASUS / ASUS System Control Interface).");
        string dll = Path.Combine(Path.GetDirectoryName(Environment.ExpandEnvironmentVariables(img.Trim().Trim('"'))), D);
        if (LoadLibrary(dll) == IntPtr.Zero) throw new Exception("Não consegui carregar " + dll);
        InitializeWinIo();
        int n = HealthyTable_FanCounts();
        if (n != 2) throw new Exception("O firmware informou " + n + " coolers; esperava 2.");
        try { temGpu = nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out gpu) == 0; } catch { temGpu = false; }
    }

    static void Escolher(int i) { HealthyTable_SetFanIndex((byte)i); Thread.Sleep(20); }
    public int LerRpm(int i) { Escolher(i); return HealthyTable_FanRPM(); }
    public int LerTempCpu() { ulong t = Thermal_Read_Cpu_Temperature(); return t > 200 ? -1 : (int)t; }
    public int LerTempGpu()
    {
        uint t; if (!temGpu) return -1;
        return nvmlDeviceGetTemperature(gpu, 0, out t) == 0 && t < 200 ? (int)t : -1;
    }
    public void AplicarManual(int[] pct)
    {
        for (int i = 0; i < 2; i++)
        {
            Escolher(i);
            HealthyTable_SetFanTestMode(1);
            HealthyTable_SetFanPwmDuty((short)(pct[i] * 255 / 100));
        }
    }
    public void AplicarAutomatico()
    {
        for (int i = 0; i < 2; i++)
        {
            Escolher(i);
            HealthyTable_SetFanTestMode(0);
            HealthyTable_SetFanPwmDuty(0);
        }
    }
}

class Servico : ServiceBase
{
    public const string Nome = "ControleCoolers";
    delegate int Retorno(IntPtr ctx, int tipo, IntPtr dados);
    [StructLayout(LayoutKind.Sequential)] struct Assinatura { public Retorno Funcao; public IntPtr Contexto; }
    [DllImport("powrprof")] static extern int PowerSettingRegisterNotification(ref Guid g, int f, ref Assinatura a, out IntPtr h);
    [DllImport("powrprof")] static extern int PowerRegisterSuspendResumeNotification(int f, ref Assinatura a, out IntPtr h);
    [DllImport("kernel32")] static extern ulong GetTickCount64();

    static Guid TelaConsole = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47"); // GUID_CONSOLE_DISPLAY_STATE
    static readonly Retorno aoTela = AoTela, aoSuspender = AoSuspender;          // referencias vivas para o codigo nativo
    static Controlador c;
    static Servico eu;
    static readonly AutoResetEvent acordar = new AutoResetEvent(false);
    static int batidas;
    static volatile bool parando;

    static long Agora() { return (long)GetTickCount64(); }
    static void Main() { Run(eu = new Servico()); }

    Servico() { ServiceName = Nome; CanShutdown = true; CanStop = true; CanHandlePowerEvent = true; }

    static void Registrar(string s, System.Diagnostics.EventLogEntryType t) { try { eu.EventLog.WriteEntry(s, t); } catch { } }

    // Falha grave: encerra; o Windows reinicia o servico e a partida devolve ao automatico.
    static void Fatal(string s) { Registrar(s, System.Diagnostics.EventLogEntryType.Error); Environment.Exit(1); }

    protected override void OnStart(string[] args)
    {
        var hw = new HardwareAsus();
        hw.AplicarAutomatico();   // limpa qualquer modo manual deixado por queda de energia ou travamento
        c = new Controlador(hw);

        IntPtr h;
        var a = new Assinatura { Funcao = aoTela };
        var b = new Assinatura { Funcao = aoSuspender };
        int r1 = PowerSettingRegisterNotification(ref TelaConsole, 2, ref a, out h);
        int r2 = PowerRegisterSuspendResumeNotification(2, ref b, out h);
        if (r1 != 0 || r2 != 0) throw new Exception("Sem avisos de suspensão do Windows (" + r1 + "/" + r2 + "); por segurança não vou controlar os coolers.");

        new Thread(LacoControle) { IsBackground = true }.Start();
        new Thread(Vigia) { IsBackground = true }.Start();
        for (int i = 0; i < 3; i++) new Thread(LacoPipe) { IsBackground = true }.Start();
    }

    protected override void OnStop() { parando = true; c.PedirAutomatico("Serviço parado."); }
    protected override void OnShutdown() { parando = true; c.PedirAutomatico("Windows desligando."); }
    protected override bool OnPowerEvent(PowerBroadcastStatus s)
    {
        if (s == PowerBroadcastStatus.Suspend || s == PowerBroadcastStatus.QuerySuspend) c.Suspender(true);
        else if (s == PowerBroadcastStatus.ResumeAutomatic || s == PowerBroadcastStatus.ResumeSuspend || s == PowerBroadcastStatus.QuerySuspendFailed) c.Suspender(false);
        return true;
    }

    // Em Modern Standby (S0) a suspensao sempre passa por "tela desligada".
    static int AoTela(IntPtr ctx, int tipo, IntPtr dados)
    {
        // POWERBROADCAST_SETTING: GUID (16) + tamanho (4) + valor
        try { bool off = Marshal.ReadInt32(dados, 20) == 0; c.Tela(off); Anotar(off ? "tela desligada" : "tela ligada"); } catch { }
        return 0;
    }
    static int AoSuspender(IntPtr ctx, int tipo, IntPtr dados)
    {
        try { if (tipo == 4) { c.Suspender(true); Anotar("suspendendo"); } else if (tipo == 7 || tipo == 18) { c.Suspender(false); Anotar("acordou"); } } catch { }
        return 0;
    }

    // So anota quando havia controle manual, para nao encher o log.
    static void Anotar(string ev) { string d = c.Descrever(); if (d.StartsWith("manual=1")) Registrar("Energia: " + ev + ". " + d, System.Diagnostics.EventLogEntryType.Information); }

    static void LacoControle()
    {
        while (!parando)
        {
            try { c.Ciclo(Agora()); } catch (Exception x) { Fatal("Erro no controle: " + x); }
            Interlocked.Increment(ref batidas);
            acordar.WaitOne(1000);
        }
    }

    static void Vigia()
    {
        int ultima = -1, iguais = 0;
        while (!parando)
        {
            Thread.Sleep(1000);
            int b = Thread.VolatileRead(ref batidas);
            iguais = b == ultima ? iguais + 1 : 0;
            ultima = b;
            if (iguais >= 15) Fatal("O controle travou por 15 s; reiniciando no automático.");
        }
    }

    static string LerLinha(Stream s)
    {
        var sb = new StringBuilder();
        while (sb.Length < 64)
        {
            int x = s.ReadByte();
            if (x < 0) return null;
            if (x == '\n') return sb.ToString().Trim();
            sb.Append((char)x);
        }
        return null;
    }

    static void LacoPipe()
    {
        var seg = new PipeSecurity();
        seg.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        seg.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        seg.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        while (!parando)
        {
            bool dono = false;
            try
            {
                using (var p = new NamedPipeServerStream(Nome, PipeDirection.InOut, 3, PipeTransmissionMode.Byte, PipeOptions.None, 256, 1024, seg))
                {
                    p.WaitForConnection();
                    string l;
                    while ((l = LerLinha(p)) != null)
                    {
                        string[] q = l.Split(' ');
                        int x, y;
                        if (q[0] == "SET" && q.Length == 3 && int.TryParse(q[1], out x) && int.TryParse(q[2], out y))
                        { dono = true; c.PedirManual(x, y, Agora()); acordar.Set(); }
                        else if (q[0] == "AUTO") { dono = false; c.Contato(Agora()); c.PedirAutomatico(""); }
                        else if (q[0] == "GET") c.Contato(Agora());
                        else break;
                        byte[] r = Encoding.UTF8.GetBytes(c.Descrever() + "\n");
                        p.Write(r, 0, r.Length);
                    }
                }
            }
            catch (IOException) { Thread.Sleep(200); }
            catch (Exception x) { Registrar("Canal: " + x, System.Diagnostics.EventLogEntryType.Warning); Thread.Sleep(1000); }
            // Quem estava no comando saiu ou travou e foi encerrado.
            if (dono) try { c.PedirAutomatico("A janela foi fechada; voltei ao automático."); } catch (Exception x) { Fatal(x.ToString()); }
        }
    }
}

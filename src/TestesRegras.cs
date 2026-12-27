using System;
class Falso : IHardware
{
    public int Cpu = 60, Gpu = 50; public int[] Rpm = { 4000, 4000 }; public int[] Pct; public int Autos;
    public int LerRpm(int i) { return Rpm[i]; }
    public int LerTempCpu() { return Cpu; }
    public int LerTempGpu() { return Gpu; }
    public void AplicarManual(int[] p) { Pct = (int[])p.Clone(); }
    public void AplicarAutomatico() { Pct = null; Autos++; }
}
static class T
{
    static int falhas;
    static void Ok(string n, bool b) { Console.WriteLine((b ? "ok     " : "FALHOU ") + n); if (!b) falhas++; }
    static bool E(Falso h, int a, int b) { return h.Pct != null && h.Pct[0] == a && h.Pct[1] == b; }
    static int Main()
    {
        long t = 0; Falso h = null; Controlador c = null;
        Action novo = () => { t = 1000; h = new Falso(); c = new Controlador(h); };
        Action<int> ciclos = n => { for (int i = 0; i < n; i++) { t += 1000; c.Contato(t); c.Ciclo(t); } };
        novo(); c.PedirManual(70, 45, t); ciclos(1); Ok("sliders independentes", E(h, 70, 45));
        c.PedirManual(0, 0, t); ciclos(1); Ok("0% negado a 60C (piso 30)", E(h, 30, 30));
        h.Cpu = 45; h.Gpu = 45; ciclos(5); Ok("piso segura por 10 s apos esfriar", E(h, 30, 30)); ciclos(8); Ok("0% liberado frio", E(h, 0, 0));
        h.Gpu = 75; ciclos(1); Ok("GPU quente tambem sobe o piso", E(h, 40, 40));
        h.Gpu = 50; h.Cpu = 88; ciclos(1); Ok("88C forca 100%", E(h, 100, 100));
        h.Cpu = 82; ciclos(20); Ok("segue 100% ate < 80C", E(h, 100, 100));
        h.Cpu = 60; ciclos(12); Ok("depois volta ao pedido/piso", E(h, 30, 30));
        novo(); c.PedirManual(60, 60, t); ciclos(1); h.Cpu = 0; ciclos(2); Ok("2 falhas de sensor toleradas", E(h, 60, 60)); ciclos(1); Ok("3 falhas => automatico", h.Pct == null);
        novo(); c.PedirManual(60, 60, t); ciclos(1); h.Rpm[1] = 0; ciclos(5); Ok("cooler parado => automatico", h.Pct == null);
        novo(); c.PedirManual(60, 60, t); ciclos(1); t += 5000; c.Ciclo(t); Ok("5 s sem contato ainda manual", h.Pct != null); t += 2000; c.Ciclo(t); Ok("7 s sem contato => automatico", h.Pct == null);
        novo(); c.PedirManual(60, 60, t); ciclos(1); c.Suspender(true); Ok("suspender => automatico na hora", h.Pct == null); ciclos(3); Ok("nao reaplica suspenso", h.Pct == null); c.Suspender(false); ciclos(1); Ok("retoma apos acordar", E(h, 60, 60));
        c.Tela(true); Ok("tela desligada => automatico na hora", h.Pct == null); t += 60000; c.Tela(false); c.Ciclo(t); Ok("acordou sem janela viva => automatico", h.Pct == null && c.Descrever().StartsWith("manual=0"));
        novo(); c.PedirManual(60, 60, t); ciclos(1); h.Pct = null; ciclos(5); Ok("reaplica se outro programa mexer", E(h, 60, 60));
        c.PedirAutomatico(""); int antes = h.Autos; ciclos(10); Ok("automatico nao escreve mais nada", h.Pct == null && h.Autos == antes);
        novo(); c.PedirManual(900, -5, t); ciclos(1); Ok("valores absurdos limitados", E(h, 100, 30));
        Console.WriteLine(falhas == 0 ? "TODOS OK" : falhas + " FALHAS"); return falhas;
    }
}

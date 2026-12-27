using System;
using System.Threading;
static class TE
{
    static int falhas;
    static void Ok(string n, bool b) { Console.WriteLine((b ? "ok     " : "FALHOU ") + n); if (!b) falhas++; }
    static bool Q(double a, double b) { return Math.Abs(a - b) < 0.01; }
    static LeituraEnergia L(bool ac, double bat, double resto) { return new LeituraEnergia { Cpu = 20, Ram = 2, Gpu = 8, NaTomada = ac, Bateria = bat, BateriaOk = true, Resto = resto }; }
    static int Main(string[] a)
    {
        if (a.Length > 0)
        {
            var m = new MedidorEnergia();
            for (int i = 0; i < 6; i++) { Thread.Sleep(1000); var x = m.Ler(); Console.WriteLine("CPU={0:F1} RAM={1:F1} GPU={2:F1} bat={3:F1} tomada={4} resto={5:F1} consumo={6:F1} entrada={7:F1} {8:F1}/{9:F1} Wh", x.Cpu, x.Ram, x.Gpu, x.Bateria, x.NaTomada, x.Resto, x.Consumo, x.Entrada, x.Restante, x.Cheia); }
            return 0;
        }
        var l = L(false, -45, -1); Ok("bateria: total medido, nada entrando", l.Medido && Q(l.Consumo, 45) && Q(l.Entrada, 0));
        l = L(true, 0, -1); Ok("tomada sem calibrar: so minimo", l.SoMinimo && Q(l.Consumo, 30));
        l = L(true, 25, 15); Ok("tomada carregando: entrada = consumo + carga", Q(l.Consumo, 45) && Q(l.Entrada, 70));
        l = L(true, -5, 15); Ok("bateria ajudando o carregador", Q(l.Consumo, 45) && Q(l.Entrada, 40));
        var c = new Calibrador(); bool v = false; for (int i = 0; i < 40; i++) v = c.Amostra(L(false, -45, -1)); Ok("aprende o resto em 40 s", v && Q(c.Resto, 15));
        c = new Calibrador(); for (int i = 0; i < 100; i++) c.Amostra(L(true, 0, -1)); Ok("nao calibra na tomada", c.Resto < 0);
        Func<bool, double, double, double, string> T = (ac, bat, resto, rest) => { var x = L(ac, bat, resto); x.Cheia = 40; x.Restante = rest; return new TemposBateria().Texto(x); };
        Ok("na bateria: 20 Wh a 40 W = 30 min", T(false, -40, 15, 20) == "Bateria dura ≈ 30 min neste consumo");
        Ok("carregando: faltam 20 Wh a 10 W = 2 h", T(true, 10, 20, 20) == "Cheia em ≈ 2 h · Fora da tomada dura ≈ 24 min");
        Ok("cheia", T(true, 0, 20, 40) == "Bateria cheia · Fora da tomada dura ≈ 48 min");
        Ok("limitada em 80%", T(true, 0, 20, 32).StartsWith("Não está carregando"));
        Ok("sem calibrar nao promete autonomia", T(true, 10, -1, 20) == "Cheia em ≈ 2 h");
        Ok("acabou de ligar na tomada, sem taxa", T(true, 0, 20, 20).StartsWith("Não está carregando"));
        var tb = new TemposBateria(); var q = L(false, -40, 15); q.Cheia = 40; q.Restante = 20; for (int i = 0; i < 60; i++) tb.Texto(q);
        q.Bateria = -80; Ok("pico de 1 s nao derruba a autonomia", tb.Texto(q) == "Bateria dura ≈ 29 min neste consumo");
        Ok("formato de horas", TemposBateria.Horas(1.25) == "1 h 15 min" && TemposBateria.Horas(1.9999) == "2 h" && TemposBateria.Horas(0.001) == "menos de 1 min");
        Console.WriteLine(falhas == 0 ? "TODOS OK" : falhas + " FALHAS"); return falhas;
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Cor
{
    public static readonly Color Fundo = Color.FromArgb(24, 26, 31), Cartao = Color.FromArgb(35, 38, 45), Trilho = Color.FromArgb(62, 67, 78),
        Texto = Color.FromArgb(236, 238, 242), Fraco = Color.FromArgb(160, 167, 180), Destaque = Color.FromArgb(56, 178, 172), Alerta = Color.FromArgb(245, 158, 66);
}

// Slider desenhado a mao: o TrackBar padrao nao acompanha o tema escuro.
class Deslizante : Control
{
    int valor = 50; bool ativo;
    public int Min = 0, Max = 100, Roda = 5, Pagina = 10;
    public event EventHandler Mudou;
    public Deslizante()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true; Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.Slider;
    }
    public int Valor { get { return valor; } }
    public bool Ativo { set { if (ativo != value) { ativo = value; Invalidate(); } } }
    public void Definir(int v, bool avisar)
    {
        v = Math.Max(Min, Math.Min(Max, v));
        if (v != valor) { valor = v; Invalidate(); }
        if (avisar && Mudou != null) Mudou(this, EventArgs.Empty);
    }
    int Raio { get { return Height / 2 - 3; } }
    void DoMouse(int x) { Definir(Min + (int)Math.Round((x - Raio - 3) * (double)(Max - Min) / Math.Max(1, Width - 2 * Raio - 6)), true); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) DoMouse(e.X); }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) DoMouse(e.X); }
    protected override void OnMouseWheel(MouseEventArgs e) { Definir(valor + Math.Sign(e.Delta) * Roda, true); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        int d = 0;
        if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) d = -1;
        else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) d = 1;
        else if (e.KeyCode == Keys.PageDown) d = -Pagina;
        else if (e.KeyCode == Keys.PageUp) d = Pagina;
        else if (e.KeyCode == Keys.Home) d = -100;
        else if (e.KeyCode == Keys.End) d = 100;
        if (d != 0) { e.Handled = true; Definir(valor + d, true); }
        base.OnKeyDown(e);
    }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        float r = Raio, y = Height / 2f, x0 = r + 3, x1 = Width - r - 3, x = x0 + (x1 - x0) * (valor - Min) / (Max - Min), esp = Math.Max(4, Height / 5f);
        Color c = ativo ? Cor.Destaque : Cor.Fraco;
        using (var p = new Pen(Cor.Trilho, esp) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, x0, y, x1, y);
        if (valor > Min) using (var p = new Pen(c, esp) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, x0, y, x, y);
        using (var b = new SolidBrush(Cor.Texto)) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
        using (var p = new Pen(c, Focused ? 4 : 2)) g.DrawEllipse(p, x - r, y - r, 2 * r, 2 * r);
    }
}

// Conversa com o servico fora da thread da interface.
class Canal
{
    readonly object trava = new object();
    readonly AutoResetEvent acordar = new AutoResetEvent(false);
    string pendente; volatile bool sair;
    readonly Action<Dictionary<string, string>> aoReceber;
    readonly Thread t;
    public Canal(Action<Dictionary<string, string>> f) { aoReceber = f; t = new Thread(Laco) { IsBackground = true }; t.Start(); }
    public void Enviar(string cmd) { lock (trava) pendente = cmd; acordar.Set(); }
    public void Fechar() { Enviar("AUTO"); sair = true; acordar.Set(); t.Join(3000); }

    void Laco()
    {
        while (!sair)
        {
            try
            {
                using (var p = new NamedPipeClientStream(".", "ControleCoolers", PipeDirection.InOut))
                {
                    p.Connect(1500);
                    var rd = new StreamReader(p, Encoding.UTF8);
                    lock (trava) pendente = null;   // conexao nova: o servico esta no automatico, nao herda comando antigo
                    while (true)
                    {
                        string cmd; lock (trava) { cmd = pendente ?? "GET"; pendente = null; }
                        byte[] b = Encoding.ASCII.GetBytes(cmd + "\n");
                        p.Write(b, 0, b.Length);
                        string l = rd.ReadLine();
                        if (l == null) throw new IOException();
                        var d = new Dictionary<string, string>();
                        foreach (string s in l.Split(new[] { ';' }, 12)) { int i = s.IndexOf('='); if (i > 0) d[s.Substring(0, i)] = s.Substring(i + 1); }
                        aoReceber(d);
                        if (sair && cmd == "AUTO") return;
                        acordar.WaitOne(500);
                        if (!sair) Thread.Sleep(120);  // junta os movimentos do slider
                    }
                }
            }
            catch (Exception) { aoReceber(null); if (!sair) Thread.Sleep(1000); }
        }
    }
}

class Janela : Form
{
    class Linha { public Label Pct, Rpm, Nota; public Deslizante S; }
    readonly Linha[] ln = new Linha[2];
    readonly Label cpu, gpu, estado, consumo, entrada, bateria, detalhe, tempos, tituloBat, turbo, turboNota; readonly CheckBox vincular; readonly Button auto, botTurbo;
    readonly Label[] pctVel = new Label[2]; readonly Deslizante[] vel = new Deslizante[2];   // 0 = padrao, 1 = turbo
    readonly System.Windows.Forms.Timer aplicar; readonly Label avisoTurbo;
    bool? turboAgora; bool turboFalhou; double mhzReal = -1;
    readonly TemposBateria calcTempos = new TemposBateria();
    readonly Canal canal; readonly float k;
    bool manual; int ignorar;   // respostas a ignorar logo apos um comando local
    int S(int v) { return (int)Math.Round(v * k); }

    Label Rotulo(Control pai, string t, int x, int y, int w, int h, float pt, Color c, ContentAlignment a, bool negrito)
    {
        var l = new Label { Text = t, Left = S(x), Top = S(y), Width = S(w), Height = S(h), ForeColor = c, TextAlign = a, AutoEllipsis = true, UseMnemonic = false,
            Font = new Font(negrito ? "Segoe UI Semibold" : "Segoe UI", pt), BackColor = Color.Transparent };
        pai.Controls.Add(l); return l;
    }
    Label Medidor(Control pai, string t, int x, out Label titulo)
    {
        titulo = Rotulo(pai, t, x, 8, 124, 20, 9, Cor.Fraco, ContentAlignment.MiddleLeft, false);
        return Rotulo(pai, "--", x, 28, 128, 36, 15, Cor.Texto, ContentAlignment.MiddleLeft, true);
    }
    Panel Cartao(int x, int y, int w, int h) { var p = new Panel { Left = S(x), Top = S(y), Width = S(w), Height = S(h), BackColor = Cor.Cartao }; Controls.Add(p); return p; }

    public Janela()
    {
        using (var g = CreateGraphics()) k = g.DpiX / 96f;
        AutoScaleMode = AutoScaleMode.None;
        Text = "Controle dos Coolers"; BackColor = Cor.Fundo; ForeColor = Cor.Texto; Font = new Font("Segoe UI", 10);
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(S(460), S(742));
        int alt = Screen.PrimaryScreen.WorkingArea.Height - S(48);
        if (ClientSize.Height > alt) { AutoScroll = true; AutoScrollMinSize = new Size(0, ClientSize.Height); ClientSize = new Size(ClientSize.Width + SystemInformation.VerticalScrollBarWidth, alt); }
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        var pc = Cartao(16, 16, 206, 72); Rotulo(pc, "CPU", 14, 0, 60, 72, 11, Cor.Fraco, ContentAlignment.MiddleLeft, false);
        cpu = Rotulo(pc, "--", 74, 0, 120, 72, 22, Cor.Texto, ContentAlignment.MiddleRight, true);
        var pg = Cartao(238, 16, 206, 72); Rotulo(pg, "GPU", 14, 0, 60, 72, 11, Cor.Fraco, ContentAlignment.MiddleLeft, false);
        gpu = Rotulo(pg, "--", 74, 0, 120, 72, 22, Cor.Texto, ContentAlignment.MiddleRight, true);

        for (int i = 0; i < 2; i++)
        {
            int n = i; var l = ln[i] = new Linha(); var p = Cartao(16, 104 + i * 114, 428, 102);
            Rotulo(p, i == 0 ? "Cooler 1 (CPU)" : "Cooler 2 (GPU)", 14, 8, 170, 28, 11, Cor.Texto, ContentAlignment.MiddleLeft, true);
            l.Rpm = Rotulo(p, "-- RPM", 190, 8, 130, 28, 11, Cor.Fraco, ContentAlignment.MiddleRight, false);
            l.Pct = Rotulo(p, "50%", 330, 8, 84, 28, 13, Cor.Texto, ContentAlignment.MiddleRight, true);
            l.S = new Deslizante { Left = S(10), Top = S(40), Width = S(408), Height = S(28), BackColor = Cor.Cartao, AccessibleName = i == 0 ? "Velocidade do cooler 1" : "Velocidade do cooler 2" };
            l.S.Mudou += (s, e) => Moveu(n); p.Controls.Add(l.S);
            l.Nota = Rotulo(p, "", 14, 72, 400, 24, 9, Cor.Fraco, ContentAlignment.MiddleLeft, false);
        }

        var pe = Cartao(16, 332, 428, 138);
        Label x; consumo = Medidor(pe, "Consumo", 14, out x); entrada = Medidor(pe, "Do carregador", 152, out x); bateria = Medidor(pe, "Bateria", 290, out tituloBat);
        tempos = Rotulo(pe, "", 14, 66, 404, 24, 9.5f, Cor.Texto, ContentAlignment.MiddleLeft, false);
        detalhe = Rotulo(pe, "", 14, 92, 400, 40, 9, Cor.Fraco, ContentAlignment.MiddleLeft, false);

        var pt = Cartao(16, 480, 428, 148);
        turbo = Rotulo(pt, "Turbo da CPU: --", 14, 4, 250, 24, 11, Cor.Texto, ContentAlignment.MiddleLeft, true);
        turboNota = Rotulo(pt, "", 14, 28, 250, 20, 9, Cor.Fraco, ContentAlignment.MiddleLeft, false);
        botTurbo = new Button { Text = "Ligar turbo", Left = S(268), Top = S(8), Width = S(150), Height = S(36), FlatStyle = FlatStyle.Flat, ForeColor = Cor.Texto, BackColor = Cor.Cartao, Enabled = false };
        botTurbo.FlatAppearance.BorderColor = Cor.Destaque;
        botTurbo.Click += (s, e) => { if (turboAgora != null) Velocidade(!turboAgora.Value); };
        pt.Controls.Add(botTurbo);
        int[] ini = new int[2]; Turbo.Carregar(out ini[0], out ini[1]);
        for (int i = 0; i < 2; i++)
        {
            int n = i, y = 54 + i * 32;
            Rotulo(pt, i == 0 ? "Padrão" : "Turbo", 14, y, 60, 28, 10, Cor.Texto, ContentAlignment.MiddleLeft, false);
            var d = vel[i] = new Deslizante { Min = i == 0 ? Turbo.Minimo : Turbo.Base, Max = i == 0 ? Turbo.Base : Turbo.Maximo, Roda = 1, Pagina = 5,
                Left = S(74), Top = S(y + 2), Width = S(258), Height = S(24), BackColor = Cor.Cartao, AccessibleName = i == 0 ? "Velocidade padrão, sem turbo" : "Velocidade máxima com turbo" };
            d.Definir(ini[i], false); d.Mudou += (s, e) => MoveuVel(n); pt.Controls.Add(d);
            pctVel[i] = Rotulo(pt, "", 336, y, 80, 28, 11, Cor.Texto, ContentAlignment.MiddleRight, true);
        }
        avisoTurbo = Rotulo(pt, "", 14, 122, 400, 20, 9, Cor.Fraco, ContentAlignment.MiddleLeft, false);
        // Espera o slider parar antes de gravar no Windows.
        aplicar = new System.Windows.Forms.Timer { Interval = 300 };
        aplicar.Tick += (s, e) => AplicarVel();
        FormClosing += (s, e) => { if (aplicar.Enabled) AplicarVel(); };
        MostrarTurbo();

        vincular = new CheckBox { Text = "Vincular os dois", Left = S(18), Top = S(642), Width = S(200), Height = S(36), ForeColor = Cor.Texto, Checked = true };
        vincular.CheckedChanged += (s, e) => { if (vincular.Checked) { ln[1].S.Definir(ln[0].S.Valor, false); Rotulos(); if (manual) Mandar(); } };
        Controls.Add(vincular);
        auto = new Button { Text = "Automático", Left = S(284), Top = S(640), Width = S(160), Height = S(40), FlatStyle = FlatStyle.Flat, ForeColor = Cor.Texto, BackColor = Cor.Cartao };
        auto.FlatAppearance.BorderColor = Cor.Destaque;
        auto.Click += (s, e) => { manual = false; ignorar = 1; canal.Enviar("AUTO"); Modo(); };
        Controls.Add(auto);
        estado = Rotulo(this, "Conectando ao serviço...", 18, 688, 426, 46, 9.5f, Cor.Fraco, ContentAlignment.MiddleLeft, false);

        IntPtr h = Handle; // garante BeginInvoke antes do primeiro retorno
#if !PREVIA
        canal = new Canal(d => { try { BeginInvoke((Action)(() => Atualizar(d))); } catch (InvalidOperationException) { } });
        FormClosing += (s, e) => canal.Fechar();
#endif
        new Thread(LacoEnergia) { IsBackground = true }.Start();
        Modo();
    }

    void LacoEnergia()
    {
        try
        {
            var m = new MedidorEnergia();
            while (true) { Thread.Sleep(1000); var l = m.Ler(); BeginInvoke((Action)(() => { MostrarEnergia(l); mhzReal = l.Mhz; if (!IsDisposed) MostrarTurbo(); })); }
        }
        catch (InvalidOperationException) { }  // janela fechada
    }
    void MoveuVel(int i) { aplicar.Stop(); aplicar.Start(); MostrarTurbo(); }
    void AplicarVel()
    {
        aplicar.Stop(); Turbo.Salvar(vel[0].Valor, vel[1].Valor);
        int mhz; bool? t = Turbo.Ler(out mhz);   // mexer no slider do modo inativo so guarda o valor
        if (t != null && Turbo.Efetivo(t.Value, mhz) != vel[t.Value ? 1 : 0].Valor * 100) Velocidade(t.Value); else MostrarTurbo();
    }
    void Velocidade(bool ligado) { turboFalhou = !Turbo.Aplicar(ligado, vel[ligado ? 1 : 0].Valor * 100); MostrarTurbo(); }
    void MostrarTurbo()
    {
        int mhz; bool? t = Turbo.Ler(out mhz); bool outro = t != null && !aplicar.Enabled && Turbo.Efetivo(t.Value, mhz) != vel[t.Value ? 1 : 0].Valor * 100;
        if (t != turboAgora) turboFalhou = turboFalhou && t == null;   // mudou de verdade: some o aviso
        turboAgora = t; botTurbo.Enabled = t != null;
        turbo.Text = Turbo.Texto(t, mhz);
        turbo.ForeColor = outro ? Cor.Alerta : t == true ? Cor.Destaque : Cor.Texto;
        if (t != null) botTurbo.Text = t.Value ? "Desligar turbo" : "Ligar turbo";
        turboNota.ForeColor = turboFalhou || outro ? Cor.Alerta : Cor.Fraco;
        turboNota.Text = turboFalhou ? "O Windows não aceitou a mudança." : t == null ? "Sem leitura do Windows" : (mhzReal > 0 ? "Agora: " + Turbo.Ghz(mhzReal, "0.00") : "") + (outro ? " · limite mudado fora do app" : "");
        for (int i = 0; i < 2; i++) { vel[i].Ativo = t == (i == 1); pctVel[i].Text = Turbo.Ghz(vel[i].Valor * 100, "0.0"); }
        bool quente = vel[1].Valor > Turbo.Quente;
        pctVel[1].ForeColor = avisoTurbo.ForeColor = quente ? Cor.Alerta : Cor.Fraco;
        if (!quente) pctVel[1].ForeColor = Cor.Texto;
        avisoTurbo.Text = quente ? "Turbo acima de 2,7 GHz esquenta em render." : "Sem turbo, o máximo é 2,5 GHz.";
    }
    static string W(double v) { return Math.Round(v) + " W"; }
    void MostrarEnergia(LeituraEnergia l)
    {
        if (IsDisposed) return;
        // Sem sinal = medido; "≈" = estimado; "≥" = so as partes com sensor.
        string sinal = l.Medido ? "" : l.SoMinimo ? "≥ " : "≈ ";
        bool ha = l.Medido || l.Cpu >= 0;
        consumo.Text = ha ? sinal + W(l.Consumo) : "--";
        entrada.Text = !l.NaTomada ? "0 W" : ha ? sinal + W(l.Entrada) : "--";
        bateria.Text = !l.BateriaOk ? "--" : (l.Bateria > 0.5 ? "+" : "") + W(l.Bateria);
        tituloBat.Text = l.Cheia > 0 ? "Bateria · " + Math.Round(l.Restante * 100 / l.Cheia) + "%" : "Bateria";
        tempos.Text = calcTempos.Texto(l);
        string p = (l.Cpu >= 0 ? "CPU " + W(l.Cpu) : "") + (l.Ram >= 0 ? " · RAM " + W(l.Ram) : "") + (l.Gpu >= 0 ? " · GPU " + W(l.Gpu) : "") + (l.Resto >= 0 ? " · Resto ≈ " + W(l.Resto) : "");
        detalhe.Text = p + "\n" + (l.Medido ? "Total medido na bateria." : l.SoMinimo ? "Use 1 min na bateria com o app aberto para calibrar o total." : "Total estimado: partes medidas + resto calibrado.");
    }

    void Moveu(int i)
    {
        if (vincular.Checked) ln[1 - i].S.Definir(ln[i].S.Valor, false);
        manual = true; ignorar = 1; Mandar(); Rotulos(); Modo();
    }
    void Mandar() { canal.Enviar("SET " + ln[0].S.Valor + " " + ln[1].S.Valor); }
    void Rotulos() { foreach (var l in ln) l.Pct.Text = manual ? l.S.Valor + "%" : "Auto"; }
    void Modo()
    {
        Rotulos();
        foreach (var l in ln) l.S.Ativo = manual;
        auto.BackColor = manual ? Cor.Cartao : Cor.Destaque; auto.ForeColor = manual ? Cor.Texto : Cor.Fundo;
        if (!manual) foreach (var l in ln) l.Nota.Text = "Arraste para assumir o controle";
    }
    static int N(Dictionary<string, string> d, string c) { string s; int v; return d.TryGetValue(c, out s) && int.TryParse(s, out v) ? v : -1; }
    static string Graus(int t) { return t > 0 ? t + " °C" : "--"; }
    static Color CorTemp(int t) { return t >= 80 ? Cor.Alerta : Cor.Texto; }

    void Atualizar(Dictionary<string, string> d)
    {
        if (IsDisposed) return;
        if (d == null)
        {
            manual = false; Modo(); cpu.Text = gpu.Text = "--"; foreach (var l in ln) l.Rpm.Text = "-- RPM";
            estado.ForeColor = Cor.Alerta; estado.Text = "Sem contato com o serviço ControleCoolers. O firmware está no comando."; return;
        }
        int tc = N(d, "cpu"), tg = N(d, "gpu");
        cpu.Text = Graus(tc); cpu.ForeColor = CorTemp(tc); gpu.Text = Graus(tg); gpu.ForeColor = CorTemp(tg);
        for (int i = 0; i < 2; i++) { int r = N(d, "r" + i); ln[i].Rpm.Text = r >= 0 ? r + " RPM" : "-- RPM"; }
        if (ignorar > 0) { ignorar--; return; }

        bool m = N(d, "manual") == 1;
        if (m != manual) { manual = m; Modo(); }
        bool emerg = N(d, "emerg") == 1, pausa = N(d, "pausa") == 1;
        if (m) for (int i = 0; i < 2; i++)
        {
            int ef = N(d, "e" + i), al = N(d, "a" + i);
            bool subiu = ef > al; ln[i].Nota.ForeColor = subiu ? Cor.Alerta : Cor.Fraco;
            ln[i].Nota.Text = subiu ? "Proteção térmica: aplicado " + ef + "%" : ef >= 0 ? "Aplicado " + ef + "%" : "";
        }
        else foreach (var l in ln) l.Nota.ForeColor = Cor.Fraco;
        string msg; d.TryGetValue("msg", out msg);
        if (emerg) { estado.ForeColor = Cor.Alerta; estado.Text = "Temperatura alta: os dois coolers em 100% até baixar de 80 °C."; }
        else if (pausa) { estado.ForeColor = Cor.Fraco; estado.Text = "Pausado: o firmware está no comando."; }
        else if (m) { estado.ForeColor = Cor.Fraco; estado.Text = "Manual. Fechar esta janela devolve os coolers ao automático."; }
        else if (!string.IsNullOrEmpty(msg)) { estado.ForeColor = Cor.Alerta; estado.Text = msg; }
        else { estado.ForeColor = Cor.Fraco; estado.Text = "Automático: o firmware da ASUS está no comando."; }
    }

    [DllImport("user32")] static extern bool SetProcessDPIAware();
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int v = 1; try { DwmSetWindowAttribute(Handle, 20, ref v, 4); } catch { } }

    [STAThread]
    static void Main()
    {
        SetProcessDPIAware();
        bool novo;
        using (new Mutex(true, "Local\\ControleCoolersJanela", out novo))
        {
            if (!novo) { IntPtr h = FindWindow(null, "Controle dos Coolers"); if (h != IntPtr.Zero) { ShowWindow(h, 9); SetForegroundWindow(h); } return; }
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Janela());
        }
    }
}

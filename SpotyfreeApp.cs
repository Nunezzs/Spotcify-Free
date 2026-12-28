using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
class App : Form
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

    static readonly Color Verde = Color.FromArgb(0, 240, 90);
    readonly string script = Path.Combine(Application.StartupPath, "comandos.ps1");
    readonly PointF botao = new PointF(610, 642), engrenagem = new PointF(1153, 90);
    int hover; // 0 = nada, 1 = botao, 2 = engrenagem
    float escala = 1, dx, dy;
    readonly CheckBox auto = new CheckBox();
    int estado; // 0 = fechado, 1 = executando, 2 = sucesso, 3 = erro

    App()
    {
        Text = "Spotyfree";
        ClientSize = new Size(610, 617);
        MinimumSize = new Size(400, 420);
        BackColor = Color.FromArgb(4, 6, 4);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        ResizeRedraw = true;

        auto.Text = "Auto (digitar Y em 3 segundos)";
        auto.AutoSize = true;
        auto.ForeColor = Color.Silver;
        auto.Location = new Point(16, ClientSize.Height - 36);
        auto.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        Controls.Add(auto);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int escuro = 1; // barra de titulo escura
        DwmSetWindowAttribute(Handle, 20, ref escuro, 4);
    }

    void GarantirScript()
    {
        if (File.Exists(script)) return;
        File.WriteAllText(script, @"# Comandos executados pelo botao central
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

function Confirmar-Marketplace {
    if ($env:SPOTY_AUTO -eq '1') {
        foreach ($n in 3,2,1) { Write-Host ""Y automatico em $n...""; Start-Sleep 1 }
        Write-Host 'Y'
        return 0
    }
    Add-Type -AssemblyName System.Windows.Forms
    $f = New-Object Windows.Forms.Form -Property @{ Text='Spotyfree'; Width=300; Height=160; StartPosition='CenterScreen'; TopMost=$true; FormBorderStyle='FixedDialog'; MaximizeBox=$false; MinimizeBox=$false }
    $l = New-Object Windows.Forms.Label -Property @{ Text='Ativar?'; Left=20; Top=20; Width=240 }
    $b = New-Object Windows.Forms.Button -Property @{ Text='Ativar'; Left=90; Top=65; Width=100; Height=32; DialogResult='OK' }
    $f.Controls.AddRange(@($l, $b))
    if ($f.ShowDialog() -eq 'OK') { Write-Host 'Y'; return 0 }
    Write-Host 'N'
    return 1
}

$codigo = (iwr -useb https://raw.githubusercontent.com/spicetify/cli/main/install.ps1).Content
$pergunta = '(?m)^\$choice = \$Host\.UI\.PromptForChoice\(.*Marketplace.*$'
if ($codigo -notmatch $pergunta) { Write-Warning 'O instalador mudou: responda a pergunta manualmente.' }
$codigo = $codigo -replace $pergunta, '$$choice = Confirmar-Marketplace'
iex $codigo
");
    }

    int Alvo(Point p)
    {
        float x = (p.X - dx) / escala, y = (p.Y - dy) / escala;
        if (Math.Pow(x - botao.X, 2) + Math.Pow(y - botao.Y, 2) <= 133 * 133) return 1;
        if (Math.Pow(x - engrenagem.X, 2) + Math.Pow(y - engrenagem.Y, 2) <= 40 * 40) return 2;
        return 0;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int novo = Alvo(e.Location);
        if (novo == hover) return;
        hover = novo;
        Cursor = hover == 0 ? Cursors.Default : Cursors.Hand;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        int alvo = Alvo(e.Location);
        if (e.Button != MouseButtons.Left || alvo == 0) return;
        try
        {
            GarantirScript();
            if (alvo == 1)
            {
                if (estado != 1) Executar();
            }
            else
                Process.Start("notepad.exe", "\"" + script + "\"");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Erro"); }
    }

    void Executar()
    {
        string comando =
            "$ErrorActionPreference = 'Stop'; $global:LASTEXITCODE = 0; " +
            "try { & '" + script.Replace("'", "''") + "'; " +
            "if ($LASTEXITCODE -ne 0) { throw ('Codigo de saida ' + $LASTEXITCODE) }; " +
            "Write-Host 'Concluido com sucesso.' -ForegroundColor Green; Start-Sleep 5; exit 0 } " +
            "catch { Write-Host ('ERRO: ' + $_) -ForegroundColor Red; " +
            "Read-Host 'Pressione Enter para fechar'; exit 1 }";

        Environment.SetEnvironmentVariable("SPOTY_AUTO", auto.Checked ? "1" : "0");
        Process p = new Process();
        p.StartInfo.FileName = "powershell.exe";
        p.StartInfo.Arguments = "-NoLogo -NoProfile -ExecutionPolicy Bypass -Command \"" + comando + "\"";
        p.SynchronizingObject = this;
        p.EnableRaisingEvents = true;
        p.Exited += delegate
        {
            estado = p.ExitCode == 0 ? 2 : 3;
            p.Dispose();
            Invalidate();
        };
        p.Start();
        estado = 1;
        Invalidate();
    }

    static void Brilho(Graphics g, float x, float y, float r, int alfa)
    {
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddEllipse(x - r, y - r, r * 2, r * 2);
            using (PathGradientBrush b = new PathGradientBrush(p))
            {
                b.CenterColor = Color.FromArgb(alfa, Verde);
                b.SurroundColors = new Color[] { Color.FromArgb(0, Verde) };
                g.FillPath(b, p);
            }
        }
    }

    static void Cadeado(Graphics g, float x, float y, float tam, float angulo, Color cor, bool furo, bool aberto = true)
    {
        GraphicsState estado = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angulo);
        g.ScaleTransform(tam / 100f, tam / 100f);
        using (Pen arco = new Pen(cor, 13))
        using (SolidBrush b = new SolidBrush(cor))
        using (GraphicsPath corpo = new GraphicsPath())
        {
            arco.StartCap = arco.EndCap = LineCap.Round;
            float x = aberto ? -17 : -30; // posicao da haste
            g.DrawArc(arco, x, -54, 60, 60, 180, 180);
            g.DrawLine(arco, x, -24, x, 2);
            if (!aberto) g.DrawLine(arco, x + 60, -24, x + 60, 2);
            corpo.AddArc(-44, -6, 24, 24, 180, 90);
            corpo.AddArc(20, -6, 24, 24, 270, 90);
            corpo.AddArc(20, 36, 24, 24, 0, 90);
            corpo.AddArc(-44, 36, 24, 24, 90, 90);
            corpo.CloseFigure();
            g.FillPath(b, corpo);
        }
        if (furo)
            using (SolidBrush b = new SolidBrush(Color.FromArgb(3, 25, 10)))
            {
                g.FillEllipse(b, -9, 14, 18, 18);
                g.FillRectangle(b, -4, 26, 8, 18);
            }
        g.Restore(estado);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;

        escala = Math.Min(ClientSize.Width / 1221f, ClientSize.Height / 1234f);
        dx = (ClientSize.Width - 1221 * escala) / 2;
        dy = (ClientSize.Height - 1234 * escala) / 2;
        g.TranslateTransform(dx, dy);
        g.ScaleTransform(escala, escala);

        // fundo
        Brilho(g, 250, -20, 420, 55);
        Brilho(g, 1240, 440, 330, 50);
        Brilho(g, 0, 1234, 480, 100);
        Brilho(g, botao.X, botao.Y, 270, hover == 1 ? 110 : 65);

        Color sombra = Color.FromArgb(18, 255, 255, 255);
        Cadeado(g, 990, 345, 165, 14, sombra, false);
        Cadeado(g, 170, 545, 130, -20, sombra, false);
        Cadeado(g, 1045, 715, 70, 14, sombra, false);
        Cadeado(g, 287, 900, 70, -20, sombra, false);

        // icone proprio (nota musical)
        using (SolidBrush v = new SolidBrush(Verde))
        using (SolidBrush preto = new SolidBrush(Color.Black))
        using (Pen haste = new Pen(Color.Black, 7))
        {
            g.FillEllipse(v, 49, 43, 94, 94);
            g.FillEllipse(preto, 72, 96, 24, 18);
            g.DrawLine(haste, 93, 105, 93, 65);
            g.DrawLine(haste, 91, 67, 117, 76);
        }

        // engrenagem
        Color corEng = hover == 2 ? Verde : Color.Silver;
        using (Pen aro = new Pen(corEng, 7))
        using (Pen dente = new Pen(corEng, 11))
        {
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                g.DrawLine(dente, engrenagem.X + c * 18, engrenagem.Y + s * 18,
                                  engrenagem.X + c * 27, engrenagem.Y + s * 27);
            }
            g.DrawEllipse(aro, engrenagem.X - 19, engrenagem.Y - 19, 38, 38);
            g.DrawEllipse(aro, engrenagem.X - 7, engrenagem.Y - 7, 14, 14);
        }

        // botao central
        using (Pen anel = new Pen(estado == 3 ? Color.Red : Verde, hover == 1 ? 10 : 7))
            g.DrawEllipse(anel, botao.X - 131, botao.Y - 131, 262, 262);
        Cadeado(g, botao.X, botao.Y, 100, 0, Color.White, true, estado == 2);

        // texto
        using (Font f = new Font("Segoe UI", 34, GraphicsUnit.Pixel))
        using (SolidBrush cinza = new SolidBrush(Color.Silver))
        using (SolidBrush v = new SolidBrush(Verde))
        {
            StringFormat sf = StringFormat.GenericTypographic;
            sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            string a = "Toque para ", b = "desbloquear";
            if (estado == 1) { a = "Aguarde, "; b = "executando..."; }
            if (estado == 2) { a = "Conclu\u00eddo com "; b = "sucesso"; }
            if (estado == 3) { a = "Erro. "; b = "Toque para tentar de novo"; v.Color = Color.Red; }
            float la = g.MeasureString(a, f, 1000, sf).Width;
            float lb = g.MeasureString(b, f, 1000, sf).Width;
            float x = 610 - (la + lb) / 2;
            g.DrawString(a, f, cinza, x, 832, sf);
            g.DrawString(b, f, v, x + la, 832, sf);
        }
    }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new App());
    }
}

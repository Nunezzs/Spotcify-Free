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
    readonly string script = Path.Combine(Application.StartupPath, "personalizar.ps1");
    readonly PointF botao = new PointF(610, 642), engrenagem = new PointF(1153, 90);
    int hover; // 0 = nada, 1 = botao, 2 = engrenagem
    float escala = 1, dx, dy;
    readonly CheckBox auto = new CheckBox();
    readonly System.Text.StringBuilder registro = new System.Text.StringBuilder();
    int progresso, modo; // modo: 0 ativar, 1 reaplicar, 2 restaurar
    readonly Pilula restaurar = new Pilula(), reaplicar = new Pilula();
    readonly Timer animacao = new Timer();
    readonly Pilula atualizar = new Pilula();

    // ATUALIZACOES: mude a versao a cada lancamento e coloque o link do seu versao.txt
    const string Versao = "1.0.3";
    const string LinkVersao = "https://raw.githubusercontent.com/Nunezzs/Spotcify-Free/main/versao.txt";
    int mostrado, passo; // porcentagem exibida
    Action concluir;
    string erroLinha, erroOrigem, erroTexto;
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);

    void Linha(string t)
    {
        registro.AppendLine(t);
        if (t.StartsWith("##ERRO|"))
        {
            string[] e = t.Split(new char[] { '|' }, 4);
            if (e.Length == 4) { erroLinha = e[1]; erroOrigem = e[2]; erroTexto = e[3]; }
        }
        string[] etapas = { "PowerShell version", "as administrator", "latest spicetify", "Downloading spicetify",
            "Extracting", "PATH", "successfully installed", "Marketplace installation script", "Concluido com sucesso" };
        int[] valores = { 10, 20, 30, 50, 60, 70, 80, 90, 100 };
        for (int i = 0; i < etapas.Length; i++)
            if (t.Contains(etapas[i])) progresso = Math.Max(progresso, valores[i]);
        Invalidate();
    }
    Process atual;
    int estado; // 0 = fechado, 1 = executando, 2 = sucesso, 3 = erro

    App()
    {
        Text = "Spotyfree";
        ClientSize = new Size(610, 617);
        MinimumSize = new Size(560, 560);
        BackColor = Color.FromArgb(4, 6, 4);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        ResizeRedraw = true;

        auto.Text = "Auto (ativar sem perguntar)";
        auto.AutoSize = true;
        auto.ForeColor = Color.Silver;
        auto.Location = new Point(16, ClientSize.Height - 36);
        auto.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        Controls.Add(auto);

        animacao.Interval = 50; // 1% a cada 50 ms (5 segundos de 0 a 100)
        animacao.Tick += delegate
        {
            passo++;
            if (mostrado < progresso) mostrado++;
            else if (mostrado < 95 && passo % 30 == 0) mostrado++; // avanca devagar enquanto espera
            Invalidate(new Rectangle(0, ClientSize.Height / 2, ClientSize.Width, ClientSize.Height / 2));
            if (mostrado < 100 || concluir == null) return;
            animacao.Stop();
            Action fim = concluir;
            concluir = null;
            fim();
        };

        Botao(reaplicar, "Reaplicar", 92, delegate { Iniciar(1); });
        Botao(restaurar, "Restaurar Spotify", 231, delegate
        {
            if (Popup("Desfazer as mudan\u00e7as e voltar ao Spotify original?", "Restaurar", "Voltar")) Iniciar(2);
        });
        Botao(atualizar, "Atualiza\u00e7\u00f5es", 370, delegate { VerificarAtualizacao(); });
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch (ArgumentException) { } // caminho de rede: fica o icone padrao

    }

    void Botao(Pilula b, string texto, int x, EventHandler clique)
    {
        b.Text = texto;
        b.SetBounds(x, 20, 136, 36);
        b.Anchor = AnchorStyles.Top;
        b.BackColor = Color.Transparent;
        b.Click += clique;
        Controls.Add(b);
    }

    void Iniciar(int novoModo)
    {
        if (estado == 1) return;
        try
        {
            GarantirScript();
            if (novoModo != 2)
            {
                if (!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable())
                {
                    Popup("Sem conex\u00e3o de rede.\nConecte-se \u00e0 internet e tente de novo.", "OK", null);
                    return;
                }
                string spotify = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Spotify\Spotify.exe");
                if (!File.Exists(spotify) &&
                    !Popup("N\u00e3o encontrei o Spotify instalado pelo site oficial.\nContinuar mesmo assim?", "Continuar", "Voltar"))
                    return;
            }
            if (novoModo == 0)
            {
                if (!auto.Checked && !Popup("Ativar modo personaliza\u00e7\u00e3o?", "Sim", "N\u00e3o")) return;
                string instalado = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"spicetify\spicetify.exe");
                bool reparar = auto.Checked || !File.Exists(instalado) ||
                    Popup("O Spicetify j\u00e1 est\u00e1 instalado. Reparar?", "Reparar", "Reinstalar");
                Environment.SetEnvironmentVariable("SPOTY_REPARO", reparar ? "1" : "0");
            }
            modo = novoModo;
            Executar();
        }
        catch (Exception ex) { Popup("Houve um erro no script, favor analisar.\n" + ex.Message, "OK", null); }
    }

    // versao.txt: linha 1 = versao, 2 = link do novo exe, 3 = SHA256, 4 = novidades
    // ao abrir, confere em segundo plano se existe versao nova
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072; // TLS 1.2
        System.Net.WebClient web = new System.Net.WebClient();
        web.DownloadStringCompleted += delegate(object o, System.Net.DownloadStringCompletedEventArgs r)
        {
            web.Dispose();
            Version nova;
            if (IsDisposed || r.Cancelled || r.Error != null) return; // sem internet: segue sem avisar
            if (!Version.TryParse(r.Result.Split('\n')[0].Trim(), out nova) || nova <= new Version(Versao)) return;
            atualizar.Text = "\u25CF Nova vers\u00e3o";
            atualizar.Cheio = true;
            atualizar.Invalidate();
            if (estado != 1) VerificarAtualizacao(); // pop-up: Atualizar ou Depois
        };
        web.DownloadStringAsync(new Uri(LinkVersao));
    }

    void VerificarAtualizacao()
    {
        if (estado == 1) { Popup("Aguarde a ativa\u00e7\u00e3o terminar.", "OK", null); return; }
        if (LinkVersao == "")
        {
            Popup("Vers\u00e3o " + Versao + "\nO link de atualiza\u00e7\u00e3o ainda n\u00e3o foi configurado.", "OK", null);
            return;
        }
        string exe = Application.ExecutablePath, novo = exe + ".novo", velho = exe + ".old";
        try
        {
            System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072; // TLS 1.2
            Cursor = Cursors.WaitCursor;
            using (System.Net.WebClient web = new System.Net.WebClient())
            {
                web.Encoding = System.Text.Encoding.UTF8;
                string[] l = web.DownloadString(LinkVersao).Replace("\r", "").Split('\n');
                if (new Version(l[0].Trim()) <= new Version(Versao))
                {
                    Popup("Voc\u00ea j\u00e1 tem a vers\u00e3o mais recente (" + Versao + ").", "OK", null);
                    return;
                }
                string nota = l.Length > 3 ? l[3].Trim() : "";
                if (!Popup("Nova vers\u00e3o " + l[0].Trim() + "\n" + nota, "Atualizar", "Depois")) return;
                if (!l[1].Trim().StartsWith("https://")) throw new Exception("O link precisa ser https.");

                web.DownloadFile(l[1].Trim(), novo);
                string hash;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                using (FileStream f = File.OpenRead(novo))
                    hash = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "");
                if (!hash.Equals(l[2].Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(novo);
                    throw new Exception("O arquivo baixado n\u00e3o confere.");
                }
            }
            File.Delete(velho);
            File.Move(exe, velho); // o Windows permite renomear o exe aberto
            try { File.Move(novo, exe); }
            catch { File.Move(velho, exe); throw; }
            Process.Start(exe, "--atualizado " + Process.GetCurrentProcess().Id);
            Close();
        }
        catch (Exception ex) { Popup("N\u00e3o foi poss\u00edvel atualizar.\n" + ex.Message, "OK", null); }
        finally { Cursor = Cursors.Default; }
    }

    string Causa()
    {
        string t = (erroTexto ?? registro.ToString()).ToLower();
        if (erroOrigem == "sintaxe") return "erro de digita\u00e7\u00e3o: confira aspas, chaves e par\u00eanteses.";
        if (t.Contains("403") || t.Contains("rate limit")) return "limite de acessos do GitHub. Tente mais tarde.";
        if (t.Contains("resolv") || t.Contains("connect") || t.Contains("conect") || t.Contains("timed out"))
            return "falha de internet ou GitHub bloqueado.";
        if (t.Contains("recognized") || t.Contains("reconhecido"))
            return "comando escrito errado ou Spicetify n\u00e3o instalado.";
        if (t.Contains("denied") || t.Contains("negado") || t.Contains("being used"))
            return "sem permiss\u00e3o. Feche o Spotify e n\u00e3o use como administrador.";
        if (t.Contains("noninteractive") || t.Contains("n\u00e3o interativo"))
            return "o instalador fez uma pergunta que o app n\u00e3o responde.";
        return "n\u00e3o identificado. Veja registro.txt.";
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
    foreach ($n in 3,2,1) { Write-Host 'Y automatico em $n...'; Start-Sleep 1 }
    return 0
}

function Confirmar-Reparo {
    if ($env:SPOTY_REPARO -eq '0') { return 1 }
    return 0
}

$codigo = (iwr -useb https://raw.githubusercontent.com/spicetify/cli/main/install.ps1).Content
$pergunta = '(?m)^\$choice = \$Host\.UI\.PromptForChoice\(.*Marketplace.*$'
if ($codigo -notmatch $pergunta) { Write-Warning 'O instalador mudou: responda a pergunta manualmente.' }
$codigo = $codigo -replace $pergunta, '$$choice = Confirmar-Marketplace'
$codigo = $codigo -replace '(?m)^\s*\$choice = \$Host\.UI\.PromptForChoice\(.*already installed.*$', '$$choice = Confirmar-Reparo'
iex $codigo
");
    }

    string Marca { get { return Path.Combine(Application.StartupPath, "ativado.txt"); } }

    // ativado = existe a marca e o script nao foi alterado depois dela
    bool Ativado()
    {
        return File.Exists(Marca) &&
            (!File.Exists(script) || File.GetLastWriteTimeUtc(script) <= File.GetLastWriteTimeUtc(Marca));
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (Ativado()) estado = 2;
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (estado == 2 && !Ativado()) { estado = 0; Invalidate(); } // script editado: libera
    }

    int Alvo(Point p)
    {
        float x = (p.X - dx) / escala, y = (p.Y - dy) / escala;
        if (Math.Pow(x - botao.X, 2) + Math.Pow(y - botao.Y, 2) <= 133 * 133) return estado == 1 ? 0 : 1;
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
                if (estado == 2) Popup("O Spicetify j\u00e1 est\u00e1 ativado.", "OK", null);
                else Iniciar(0);
            }
            else
                if (Popup("Fun\u00e7\u00e3o somente para desenvolvedores.\nSe voc\u00ea n\u00e3o for, n\u00e3o mexa.", "Continuar", "Voltar"))
                    Process.Start("notepad.exe", "\"" + script + "\"");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Erro"); }
    }

    void Executar()
    {
        string caminho = "'" + script.Replace("'", "''") + "'";
        string acao;
        if (modo == 0)
            acao = "$t = $null; $e = $null; " +
                "[void][System.Management.Automation.Language.Parser]::ParseFile(" + caminho + ", [ref]$t, [ref]$e); " +
                "if ($e) { Write-Host ('##ERRO|' + $e[0].Extent.StartLineNumber + '|sintaxe|' + $e[0].Message); exit 1 }; " +
                "& " + caminho + "; ";
        else
            acao = "& (Join-Path $env:LOCALAPPDATA 'spicetify\\spicetify.exe') " +
                (modo == 1 ? "backup apply" : "restore") + "; ";

        string comando =
            "$ErrorActionPreference = 'Stop'; $global:LASTEXITCODE = 0; " +
            "try { " + acao +
            "if ($LASTEXITCODE -ne 0) { throw ('Codigo de saida ' + $LASTEXITCODE) }; " +
            "Write-Host 'Concluido com sucesso.'; exit 0 } " +
            "catch { $i = $_.InvocationInfo; $o = 'instalador'; if ($i.ScriptName) { $o = Split-Path $i.ScriptName -Leaf }; " +
            "$m = $_.Exception.Message -replace '\\s+', ' '; " +
            "Write-Host ('##ERRO|' + $i.ScriptLineNumber + '|' + $o + '|' + $m); exit 1 }";

        Process p = new Process();
        p.StartInfo.FileName = "powershell.exe";
        p.StartInfo.Arguments = "-NoLogo -NonInteractive -NoProfile -ExecutionPolicy Bypass -Command \"" + comando + "\"";
        p.StartInfo.UseShellExecute = false;
        p.StartInfo.CreateNoWindow = true; // PowerShell invisivel
        p.StartInfo.RedirectStandardOutput = true;
        p.StartInfo.RedirectStandardError = true;
        DataReceivedEventHandler saida = delegate(object o, DataReceivedEventArgs a)
        {
            if (a.Data != null && !IsDisposed)
                BeginInvoke((MethodInvoker)delegate { Linha(a.Data); });
        };
        p.OutputDataReceived += saida;
        p.ErrorDataReceived += saida;
        p.SynchronizingObject = this;
        p.EnableRaisingEvents = true;
        p.Exited += delegate
        {
            bool ok = p.ExitCode == 0;
            if (ok && modo != 2)
                try { File.WriteAllText(Marca, "ok"); }
                catch (Exception ex) { Popup("N\u00e3o foi poss\u00edvel salvar: " + ex.Message, "OK", null); }
            p.WaitForExit(); // recebe o restante do texto
            atual = null;
            p.Dispose();
            // os comandos ficam ocultos; o detalhe do erro vai para um arquivo
            try { File.WriteAllText(Path.Combine(Application.StartupPath, "registro.txt"), registro.ToString()); }
            catch (IOException) { }
            if (!ok)
            {
                animacao.Stop();
                estado = 3;
                restaurar.Enabled = reaplicar.Enabled = true;
                Invalidate();
                string onde = erroLinha == null ? "" :
                    "\nLinha " + erroLinha + (erroOrigem == "personalizar.ps1" || erroOrigem == "sintaxe" ? " do personalizar.ps1" : " (" + (modo == 0 ? "instalador" : "comando do app") + ")");
                Popup("Houve um erro no script, favor analisar." + onde + "\nPoss\u00edvel problema: " + Causa(), "OK", null);
                return;
            }
            progresso = 100;
            concluir = delegate // roda quando a barra chega a 100
            {
                restaurar.Enabled = reaplicar.Enabled = true;
                if (modo == 2)
                {
                    try { File.Delete(Marca); }
                    catch (IOException) { }
                    estado = 0;
                    Invalidate();
                    Popup("Spotify restaurado.", "OK", null);
                    return;
                }
                estado = 2;
                Invalidate();
                Timer fechar = new Timer();
                fechar.Interval = 900; // fecha em menos de 1 segundo
                fechar.Tick += delegate { fechar.Stop(); Close(); };
                fechar.Start();
            };
            hover = 0;
            Cursor = Cursors.Default;
        };
        erroLinha = erroOrigem = erroTexto = null;
        restaurar.Enabled = reaplicar.Enabled = false;
        registro.Length = 0;
        progresso = mostrado = 0;
        concluir = null;
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        atual = p;
        animacao.Start();
        estado = 1;
        Invalidate();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (atual == null) return;
        if (!Popup("Ativa\u00e7\u00e3o em andamento. Cancelar e sair?", "Sair", "Continuar")) e.Cancel = true;
        else if (atual != null) atual.Kill();
    }

    bool Popup(string texto, string sim, string nao)
    {
        using (Dialogo d = new Dialogo(texto, sim, nao))
            return d.ShowDialog(this) == DialogResult.OK;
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
            float h = aberto ? -17 : -30; // posicao da haste
            g.DrawArc(arco, h, -54, 60, 60, 180, 180);
            g.DrawLine(arco, h, -24, h, 2);
            if (!aberto) g.DrawLine(arco, h + 60, -24, h + 60, 2);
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
            string a = "Toque para ", b = "personalizar";
            if (estado == 1) { a = "Aguarde, "; b = "executando..."; }
            if (estado == 2) { a = "Conclu\u00eddo com "; b = "sucesso"; }
            if (estado == 3) { a = "Erro. "; b = "Toque para tentar de novo"; v.Color = Color.Red; }
            float la = g.MeasureString(a, f, 1000, sf).Width;
            float lb = g.MeasureString(b, f, 1000, sf).Width;
            float x = 610 - (la + lb) / 2;
            g.DrawString(a, f, cinza, x, 832, sf);
            g.DrawString(b, f, v, x + la, 832, sf);
        }

        if (estado == 1 || estado == 2)
            using (SolidBrush trilho = new SolidBrush(Color.FromArgb(35, 45, 38)))
            using (SolidBrush cheio = new SolidBrush(Verde))
            using (Font f = new Font("Segoe UI", 30, GraphicsUnit.Pixel))
            {
                g.FillRectangle(trilho, 360, 910, 500, 14);
                g.FillRectangle(cheio, 360, 910, 5 * mostrado, 14);
                StringFormat meio = new StringFormat();
                meio.Alignment = StringAlignment.Center;
                g.DrawString(mostrado + "%", f, cheio, 610, 940, meio);
            }

        g.ResetTransform();
        using (Font f = new Font("Segoe UI", 8.5f))
            TextRenderer.DrawText(g, "Desenvolvido by JN", f,
                new Rectangle(0, ClientSize.Height - 34, ClientSize.Width - 14, 22),
                Color.Gray, TextFormatFlags.Right);
    }

    [STAThread]
    static void Main(string[] args)
    {
        int antigo;
        if (args.Length == 2 && args[0] == "--atualizado" && int.TryParse(args[1], out antigo))
            try { Process.GetProcessById(antigo).WaitForExit(5000); }
            catch (ArgumentException) { } // a versao antiga ja fechou
        bool primeiro;
        using (new System.Threading.Mutex(true, "Local\\SpotyfreeJN", out primeiro))
        {
            if (!primeiro) // ja aberto: traz a janela para a frente
            {
                Process eu = Process.GetCurrentProcess();
                foreach (Process o in Process.GetProcessesByName(eu.ProcessName))
                    if (o.Id != eu.Id && o.MainWindowHandle != IntPtr.Zero)
                    {
                        ShowWindow(o.MainWindowHandle, 9);
                        SetForegroundWindow(o.MainWindowHandle);
                    }
                return;
            }
            Application.EnableVisualStyles();
            Application.Run(new App());
        }
    }
}

static class Forma
{
    public static GraphicsPath Redondo(RectangleF r, float raio)
    {
        float d = raio * 2;
        GraphicsPath p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

class Pilula : Button
{
    public bool Cheio;
    bool sobre;
    protected override void OnMouseEnter(EventArgs e) { sobre = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { sobre = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        if (BackColor.A == 0) base.OnPaintBackground(e); // mostra o fundo da janela
        else g.Clear(Color.FromArgb(8, 16, 11));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color verde = Color.FromArgb(0, 240, 90);
        RectangleF r = new RectangleF(3, 3, Width - 7, Height - 7);
        using (GraphicsPath p = Forma.Redondo(r, r.Height / 2))
        {
            if (sobre || Focused)
                using (Pen brilho = new Pen(Color.FromArgb(70, verde), 6)) g.DrawPath(brilho, p);
            if (Cheio)
                using (LinearGradientBrush b = new LinearGradientBrush(ClientRectangle, Color.FromArgb(70, 255, 140), Color.FromArgb(0, 200, 75), 90f))
                    g.FillPath(b, p);
            else
                using (Pen borda = new Pen(Color.FromArgb(90, 120, 100), 1.5f)) g.DrawPath(borda, p);
        }
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Cheio ? Color.Black : Enabled ? Color.Gainsboro : Color.Gray,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

class Dialogo : Form
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
    static readonly Color Verde = Color.FromArgb(0, 240, 90);

    protected override CreateParams CreateParams
    {
        get { CreateParams c = base.CreateParams; c.ClassStyle |= 0x20000; return c; } // sombra
    }

    public Dialogo(string texto, string sim, string nao)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        ClientSize = new Size(400, 270);
        BackColor = Color.FromArgb(8, 16, 11);
        DoubleBuffered = true;

        Label l = new Label();
        l.Text = texto;
        l.SetBounds(28, 92, 344, 110);
        l.TextAlign = ContentAlignment.MiddleCenter;
        l.ForeColor = Color.White;
        l.BackColor = Color.Transparent;
        l.Font = new Font("Segoe UI Semibold", 11.5f);
        Controls.Add(l);

        Pilula s = new Pilula();
        s.Cheio = true;
        s.Text = sim;
        s.DialogResult = DialogResult.OK;
        s.Font = new Font("Segoe UI Semibold", 10);
        s.SetBounds(nao == null ? 125 : 45, 210, 150, 44);
        Controls.Add(s);
        AcceptButton = s;

        if (nao != null)
        {
            Pilula n = new Pilula();
            n.Text = nao;
            n.DialogResult = DialogResult.Cancel;
            n.Font = s.Font;
            n.SetBounds(205, 210, 150, 44);
            Controls.Add(n);
            CancelButton = n;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int redondo = 2; // cantos arredondados do Windows 11
        if (DwmSetWindowAttribute(Handle, 33, ref redondo, 4) != 0)
            using (GraphicsPath p = Forma.Redondo(new RectangleF(0, 0, Width, Height), 18))
                Region = new Region(p);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle topo = new Rectangle(0, 0, Width, 130);
        using (LinearGradientBrush b = new LinearGradientBrush(topo, Color.FromArgb(14, 62, 32), BackColor, 90f))
            g.FillRectangle(b, topo);

        float cx = Width / 2f;
        for (int i = 4; i > 0; i--) // brilho em volta do icone
            using (SolidBrush b = new SolidBrush(Color.FromArgb(16, Verde)))
                g.FillEllipse(b, cx - 26 - i * 6, 52 - 26 - i * 6, 52 + i * 12, 52 + i * 12);
        using (SolidBrush b = new SolidBrush(Verde)) g.FillEllipse(b, cx - 26, 26, 52, 52);
        using (Pen arco = new Pen(Color.Black, 4))
        using (SolidBrush preto = new SolidBrush(Color.Black))
        {
            g.DrawArc(arco, cx - 9, 37, 18, 18, 180, 180);
            g.DrawLine(arco, cx - 9, 46, cx - 9, 53);
            g.FillRectangle(preto, cx - 13, 52, 26, 17);
        }

        using (GraphicsPath p = Forma.Redondo(new RectangleF(1, 1, Width - 3, Height - 3), 10))
        using (Pen borda = new Pen(Color.FromArgb(120, Verde), 1.5f))
            g.DrawPath(borda, p);
    }
}

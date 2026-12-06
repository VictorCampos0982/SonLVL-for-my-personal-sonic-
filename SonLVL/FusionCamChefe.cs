// Fusion Port lote16 R2b: limites de camera e chefe no SonLVL.
// Le e grava direto nas fontes reais que o jogo usa:
//   limites -> asm-129\_inc\LevelSizeArray.asm (linha "lvlsize ... ; MZ3: ...")
//   chefe   -> asm-129\lote10\<ATO>\<ATO>.asm (linha "dc.w id, x, y ; boss ...")
// O mapa fase->fonte fica em "fusionport-camchefe.ini" (pasta do INI do projeto).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using SonicRetro.SonLVL.API;

namespace SonicRetro.SonLVL.GUI
{
	public partial class MainForm
	{
		internal class FpInfo
		{
			public string Section;
			public string SizeFile, SizeSlot;
			public int SizeLine = -1, Left, Right, Top, Bottom;
			public string BossFile;
			public int BossLine = -1, BossId, BossX, BossY;
			public bool HasSize { get { return SizeLine >= 0; } }
			public bool HasBoss { get { return BossLine >= 0; } }
			public bool BossFixed { get { return BossX != 0xFFFF && BossY != 0xFFFF; } }
		}

		internal const int FpTelaL = 320, FpTelaA = 224;
		internal const string FpMapaNome = "fusionport-camchefe.ini";
		static readonly Encoding FpEnc = Encoding.GetEncoding(28591);
		static readonly Regex FpSizeRx = new Regex(@"^(\s*lvlsize\s)\s*([^,;]+),([^,;]+),([^,;]+),([^,;]+?)(\s*;.*)$");
		static readonly Regex FpBossRx = new Regex(@"^(\s*dc\.w\s+)([^,;]+),([^,;]+),([^,;]+?)(\s*;\s*boss\b.*)$", RegexOptions.IgnoreCase);

		enum FpLimiteArraste { Nenhum, Esquerda, Direita, Topo, Baixo }

		struct FpLimiteHit
		{
			public FpLimiteArraste Limite;
			public int Ajuste;
		}

		internal FpInfo fpInfo;
		string fpLevelKey, fpIniDir;
		ToolStripMenuItem fpShowItem, fpEditItem;
		FpLimiteArraste fpArrastando;
		int fpArrasteOffset, fpArrasteAjuste, fpArrasteOriginal;

		internal static int FpParse(string s)
		{
			s = s.Trim();
			bool neg = s.StartsWith("-");
			if (neg) s = s.Substring(1).Trim();
			int v;
			if (s.StartsWith("$")) v = int.Parse(s.Substring(1), NumberStyles.HexNumber);
			else if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) v = int.Parse(s.Substring(2), NumberStyles.HexNumber);
			else v = int.Parse(s, CultureInfo.InvariantCulture);
			return neg ? -v : v;
		}

		internal static string FpFmt(int v)
		{
			if (v == 0) return "0";
			return v < 0 ? "-$" + (-v).ToString("X") : "$" + v.ToString("X");
		}

		static Dictionary<string, Dictionary<string, string>> FpLerMapa(string path)
		{
			var r = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
			Dictionary<string, string> cur = null;
			foreach (string raw in File.ReadAllLines(path))
			{
				string l = raw.Trim();
				if (l.Length == 0 || l.StartsWith(";") || l.StartsWith("#")) continue;
				if (l.StartsWith("[") && l.EndsWith("]"))
				{
					cur = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
					r[l.Substring(1, l.Length - 2)] = cur;
				}
				else if (cur != null && l.Contains("="))
				{
					int i = l.IndexOf('=');
					cur[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim();
				}
			}
			return r;
		}

		static string[] FpLerLinhas(string file) { return FpEnc.GetString(File.ReadAllBytes(file)).Split('\n'); }

		static int FpAcharSize(string[] lines, string slot)
		{
			Regex c = new Regex(@";\s*" + Regex.Escape(slot) + ":");
			for (int i = 0; i < lines.Length; i++)
			{
				Match m = FpSizeRx.Match(lines[i].TrimEnd('\r'));
				if (m.Success && c.IsMatch(m.Groups[6].Value)) return i;
			}
			return -1;
		}

		static int FpAcharBoss(string[] lines)
		{
			for (int i = 0; i < lines.Length; i++)
				if (FpBossRx.IsMatch(lines[i].TrimEnd('\r'))) return i;
			return -1;
		}

		/// <summary>Le o mapa e as fontes para a secao (nome da fase no INI). Retorna null se a fase nao estiver no mapa.</summary>
		internal static FpInfo FpCarregar(string iniDir, string section)
		{
			string mapa = Path.Combine(iniDir, FpMapaNome);
			if (section == null || !File.Exists(mapa)) return null;
			var secs = FpLerMapa(mapa);
			Dictionary<string, string> s;
			if (!secs.TryGetValue(section, out s)) return null;
			FpInfo fi = new FpInfo() { Section = section };
			string v;
			if (s.TryGetValue("limites", out v) && v.Contains("|"))
			{
				fi.SizeFile = Path.GetFullPath(Path.Combine(iniDir, v.Substring(0, v.IndexOf('|'))));
				fi.SizeSlot = v.Substring(v.IndexOf('|') + 1).Trim();
				if (File.Exists(fi.SizeFile))
				{
					string[] lines = FpLerLinhas(fi.SizeFile);
					int i = FpAcharSize(lines, fi.SizeSlot);
					if (i >= 0)
					{
						Match m = FpSizeRx.Match(lines[i].TrimEnd('\r'));
						fi.Left = FpParse(m.Groups[2].Value); fi.Right = FpParse(m.Groups[3].Value);
						fi.Top = FpParse(m.Groups[4].Value); fi.Bottom = FpParse(m.Groups[5].Value);
						fi.SizeLine = i;
					}
				}
			}
			if (s.TryGetValue("chefe", out v))
			{
				fi.BossFile = Path.GetFullPath(Path.Combine(iniDir, v));
				if (File.Exists(fi.BossFile))
				{
					string[] lines = FpLerLinhas(fi.BossFile);
					int i = FpAcharBoss(lines);
					if (i >= 0)
					{
						Match m = FpBossRx.Match(lines[i].TrimEnd('\r'));
						fi.BossId = FpParse(m.Groups[2].Value); fi.BossX = FpParse(m.Groups[3].Value); fi.BossY = FpParse(m.Groups[4].Value);
						fi.BossLine = i;
					}
				}
			}
			return fi;
		}

		static void FpGravarLinha(string file, int line, string novo)
		{
			string[] lines = FpLerLinhas(file);
			bool cr = lines[line].EndsWith("\r");
			lines[line] = novo + (cr ? "\r" : "");
			File.Copy(file, file + ".antes-sonlvl", true);
			File.WriteAllBytes(file, FpEnc.GetBytes(string.Join("\n", lines)));
		}

		/// <summary>Grava os limites na linha lvlsize do slot (mantem o comentario).</summary>
		internal static string FpGravarLimites(FpInfo fi, int l, int r, int t, int b)
		{
			string[] lines = FpLerLinhas(fi.SizeFile);
			int i = FpAcharSize(lines, fi.SizeSlot);
			if (i < 0) throw new Exception("Linha lvlsize de " + fi.SizeSlot + " nao encontrada em " + fi.SizeFile);
			Match m = FpSizeRx.Match(lines[i].TrimEnd('\r'));
			string novo = m.Groups[1].Value + string.Format("{0,5}, {1,5}, {2,5}, {3,5}", FpFmt(l), FpFmt(r), FpFmt(t), FpFmt(b)) + m.Groups[6].Value;
			FpGravarLinha(fi.SizeFile, i, novo);
			return novo;
		}

		/// <summary>Grava tipo/x/y do chefe na linha "dc.w ... ; boss" (mantem o comentario).</summary>
		internal static string FpGravarChefe(FpInfo fi, int id, int x, int y)
		{
			string[] lines = FpLerLinhas(fi.BossFile);
			int i = FpAcharBoss(lines);
			if (i < 0) throw new Exception("Linha do chefe nao encontrada em " + fi.BossFile);
			Match m = FpBossRx.Match(lines[i].TrimEnd('\r'));
			string novo = m.Groups[1].Value + "$" + id.ToString("X2") + ", $" + x.ToString("X") + ", $" + y.ToString("X") + m.Groups[5].Value;
			FpGravarLinha(fi.BossFile, i, novo);
			return novo;
		}

		void FpCriarMenu()
		{
			fpShowItem = new ToolStripMenuItem("Mostrar limites da câmera e chefe (Fusion Port)") { Checked = true, CheckOnClick = true };
			fpShowItem.CheckedChanged += (s, e) => DrawLevel();
			fpEditItem = new ToolStripMenuItem("Limites da câmera / chefe (Fusion Port)...", null, (s, e) => FpAbrirEditor()) { Enabled = false };
			viewToolStripMenuItem.DropDownItems.Add(new ToolStripSeparator());
			viewToolStripMenuItem.DropDownItems.Add(fpShowItem);
			editToolStripMenuItem.DropDownItems.Add(new ToolStripSeparator());
			editToolStripMenuItem.DropDownItems.Add(fpEditItem);
		}

		void FpAposCarregar()
		{
			if (fpIniDir == null) fpIniDir = Environment.CurrentDirectory;
			try { fpInfo = FpCarregar(fpIniDir, fpLevelKey); }
			catch (Exception ex) { fpInfo = null; Log(new string[] { "FusionPort camchefe: " + ex.Message }); }
			if (fpEditItem != null) fpEditItem.Enabled = fpInfo != null && (fpInfo.HasSize || fpInfo.HasBoss);
			if (fpProvaKey != null && fpProvaKey == fpLevelKey)
				BeginInvoke(new Action(FpProvaTirar));
		}

		static void FpTexto(Graphics g, string s, Font f, Brush b, float x, float y)
		{
			foreach (var o in new[] { new PointF(-1, -1), new PointF(1, -1), new PointF(-1, 1), new PointF(1, 1), new PointF(2, 2) })
				g.DrawString(s, f, Brushes.Black, x + o.X * f.Size / 9, y + o.Y * f.Size / 9);
			g.DrawString(s, f, b, x, y);
		}

		void FpDesenhar(Graphics g, Point camera)
		{
			if (fpInfo == null || fpShowItem == null || !fpShowItem.Checked) return;
			if (!(CurrentTab == Tab.Objects || CurrentTab == Tab.Foreground || CurrentTab == Tab.Collision)) return;
			FpDesenharZ(g, camera, ZoomLevel);
		}

		bool FpPodeArrastar(ScrollingPanel panel)
		{
			return loaded && fpInfo != null && fpInfo.HasSize && fpShowItem != null && fpShowItem.Checked &&
				((panel == objectPanel && CurrentTab == Tab.Objects) ||
				 (panel == foregroundPanel && CurrentTab == Tab.Foreground) ||
				 (panel == collisionPanel && CurrentTab == Tab.Collision));
		}

		static float FpDistanciaVertical(float x, float y, float linhaX, float topo, float baixo)
		{
			float dx = Math.Abs(x - linhaX);
			float dy = y < topo ? topo - y : y > baixo ? y - baixo : 0;
			return (float)Math.Sqrt(dx * dx + dy * dy);
		}

		static float FpDistanciaHorizontal(float x, float y, float linhaY, float esquerda, float direita)
		{
			float dx = x < esquerda ? esquerda - x : x > direita ? x - direita : 0;
			float dy = Math.Abs(y - linhaY);
			return (float)Math.Sqrt(dx * dx + dy * dy);
		}

		static void FpConsiderarLimite(FpLimiteArraste limite, int ajuste, float distancia, ref FpLimiteHit melhor, ref float menorDistancia)
		{
			if (distancia < menorDistancia)
			{
				melhor.Limite = limite;
				melhor.Ajuste = ajuste;
				menorDistancia = distancia;
			}
		}

		FpLimiteHit FpAcharLimite(ScrollingPanel panel, MouseEventArgs e)
		{
			float zoom = (float)ZoomLevel;
			float x = e.X, y = e.Y;
			float esquerda = (fpInfo.Left - panel.HScrollValue) * zoom;
			float direita = (fpInfo.Right - panel.HScrollValue) * zoom;
			float topo = (fpInfo.Top - panel.VScrollValue) * zoom;
			float baixo = (fpInfo.Bottom - panel.VScrollValue) * zoom;
			float direitaTela = direita + (FpTelaL - 1) * zoom;
			float baixoTela = baixo + (FpTelaA - 1) * zoom;
			FpLimiteHit melhor = new FpLimiteHit() { Limite = FpLimiteArraste.Nenhum };
			float menorDistancia = 8.1f;
			FpConsiderarLimite(FpLimiteArraste.Esquerda, 0, FpDistanciaVertical(x, y, esquerda, topo, baixo), ref melhor, ref menorDistancia);
			FpConsiderarLimite(FpLimiteArraste.Direita, 0, FpDistanciaVertical(x, y, direita, topo, baixo), ref melhor, ref menorDistancia);
			FpConsiderarLimite(FpLimiteArraste.Topo, 0, FpDistanciaHorizontal(x, y, topo, esquerda, direita), ref melhor, ref menorDistancia);
			FpConsiderarLimite(FpLimiteArraste.Baixo, 0, FpDistanciaHorizontal(x, y, baixo, esquerda, direita), ref melhor, ref menorDistancia);
			FpConsiderarLimite(FpLimiteArraste.Esquerda, 0, FpDistanciaVertical(x, y, esquerda, topo, baixoTela), ref melhor, ref menorDistancia);
			FpConsiderarLimite(FpLimiteArraste.Direita, -(FpTelaL - 1), FpDistanciaVertical(x, y, direitaTela, topo, baixoTela), ref melhor, ref menorDistancia);
			FpConsiderarLimite(FpLimiteArraste.Topo, 0, FpDistanciaHorizontal(x, y, topo, esquerda, direitaTela), ref melhor, ref menorDistancia);
			FpConsiderarLimite(FpLimiteArraste.Baixo, -(FpTelaA - 1), FpDistanciaHorizontal(x, y, baixoTela, esquerda, direitaTela), ref melhor, ref menorDistancia);
			return melhor;
		}

		static int FpValorLimite(FpInfo fi, FpLimiteArraste limite)
		{
			switch (limite)
			{
				case FpLimiteArraste.Esquerda: return fi.Left;
				case FpLimiteArraste.Direita: return fi.Right;
				case FpLimiteArraste.Topo: return fi.Top;
				case FpLimiteArraste.Baixo: return fi.Bottom;
				default: return 0;
			}
		}

		static void FpDefinirLimite(FpInfo fi, FpLimiteArraste limite, int valor)
		{
			switch (limite)
			{
				case FpLimiteArraste.Esquerda: fi.Left = valor; break;
				case FpLimiteArraste.Direita: fi.Right = valor; break;
				case FpLimiteArraste.Topo: fi.Top = valor; break;
				case FpLimiteArraste.Baixo: fi.Bottom = valor; break;
			}
		}

		static Cursor FpCursorLimite(FpLimiteArraste limite)
		{
			return limite == FpLimiteArraste.Esquerda || limite == FpLimiteArraste.Direita ? Cursors.SizeWE : Cursors.SizeNS;
		}

		bool FpMouseDown(ScrollingPanel panel, MouseEventArgs e)
		{
			if (e.Button != MouseButtons.Left || !FpPodeArrastar(panel)) return false;
			FpLimiteHit hit = FpAcharLimite(panel, e);
			if (hit.Limite == FpLimiteArraste.Nenhum) return false;
			bool horizontal = hit.Limite == FpLimiteArraste.Esquerda || hit.Limite == FpLimiteArraste.Direita;
			int mouse = (int)((horizontal ? e.X : e.Y) / ZoomLevel) + (horizontal ? panel.HScrollValue : panel.VScrollValue);
			fpArrastando = hit.Limite;
			fpArrasteAjuste = hit.Ajuste;
			fpArrasteOriginal = FpValorLimite(fpInfo, hit.Limite);
			fpArrasteOffset = fpArrasteOriginal - mouse - fpArrasteAjuste;
			panel.PanelCursor = FpCursorLimite(hit.Limite);
			return true;
		}

		bool FpMouseMove(ScrollingPanel panel, MouseEventArgs e)
		{
			if (fpArrastando != FpLimiteArraste.Nenhum)
			{
				bool horizontal = fpArrastando == FpLimiteArraste.Esquerda || fpArrastando == FpLimiteArraste.Direita;
				int mouse = (int)((horizontal ? e.X : e.Y) / ZoomLevel) + (horizontal ? panel.HScrollValue : panel.VScrollValue);
				int valor = mouse + fpArrasteOffset + fpArrasteAjuste;
				switch (fpArrastando)
				{
					case FpLimiteArraste.Esquerda: valor = Math.Max(0, Math.Min(valor, fpInfo.Right)); break;
					case FpLimiteArraste.Direita: valor = Math.Max(fpInfo.Left, Math.Min(valor, 0xFFFF)); break;
					case FpLimiteArraste.Topo: valor = Math.Max(-0x8000, Math.Min(valor, fpInfo.Bottom)); break;
					case FpLimiteArraste.Baixo: valor = Math.Max(fpInfo.Top, Math.Min(valor, 0xFFFF)); break;
				}
				if (valor != FpValorLimite(fpInfo, fpArrastando))
				{
					FpDefinirLimite(fpInfo, fpArrastando, valor);
					DrawLevel();
				}
				panel.PanelCursor = FpCursorLimite(fpArrastando);
				return true;
			}
			if (!FpPodeArrastar(panel)) return false;
			FpLimiteHit hit = FpAcharLimite(panel, e);
			if (hit.Limite == FpLimiteArraste.Nenhum)
			{
				if (panel != objectPanel) panel.PanelCursor = Cursors.Default;
				return false;
			}
			panel.PanelCursor = FpCursorLimite(hit.Limite);
			return true;
		}

		bool FpMouseUp(ScrollingPanel panel, MouseEventArgs e)
		{
			if (fpArrastando == FpLimiteArraste.Nenhum) return false;
			FpLimiteArraste limite = fpArrastando;
			bool mudou = FpValorLimite(fpInfo, limite) != fpArrasteOriginal;
			fpArrastando = FpLimiteArraste.Nenhum;
			panel.PanelCursor = Cursors.Default;
			if (mudou)
			{
				try
				{
					FpGravarLimites(fpInfo, fpInfo.Left, fpInfo.Right, fpInfo.Top, fpInfo.Bottom);
					FpAposCarregarSoDados();
				}
				catch (Exception ex)
				{
					FpDefinirLimite(fpInfo, limite, fpArrasteOriginal);
					DrawLevel();
					MessageBox.Show(this, "Não foi possível salvar os limites da câmera: " + ex.Message, "Fusion Port", MessageBoxButtons.OK, MessageBoxIcon.Error);
				}
			}
			else
				DrawLevel();
			return true;
		}

		void FpDesenharZ(Graphics g, Point camera, double zoom)
		{
			if (fpInfo == null) return;
			float k = (float)Math.Max(1, 1 / zoom);
			using (Font f = new Font("Arial", 11 * k, FontStyle.Bold, GraphicsUnit.Pixel))
			{
				float ty = 66 * k; // abaixo do HUD do SonLVL (LEVEL SIZE / OBJECTS / RINGS)
				if (fpInfo.HasSize)
				{
					Rectangle r = new Rectangle(fpInfo.Left - camera.X, fpInfo.Top - camera.Y, fpInfo.Right - fpInfo.Left + FpTelaL - 1, fpInfo.Bottom - fpInfo.Top + FpTelaA - 1);
					using (Pen p = new Pen(Color.Yellow, 3 * k))
						g.DrawRectangle(p, r);
					using (Pen p = new Pen(Color.Orange, 1.5f * k) { DashStyle = DashStyle.Dash })
						g.DrawRectangle(p, fpInfo.Left - camera.X, fpInfo.Top - camera.Y, Math.Max(fpInfo.Right - fpInfo.Left, 1), Math.Max(fpInfo.Bottom - fpInfo.Top, 1));
					FpTexto(g, "CÂMERA (" + fpInfo.SizeSlot + "): esquerda " + FpFmt(fpInfo.Left) + "  direita " + FpFmt(fpInfo.Right) + "  topo " + FpFmt(fpInfo.Top) + "  baixo " + FpFmt(fpInfo.Bottom)
						+ "   [arraste uma borda amarela ou laranja para ajustar X/Y]", f, Brushes.Yellow, Math.Max(r.X, 0) + 4 * k, Math.Max(r.Y, 0) + ty);
					ty += 14 * k;
				}
				if (fpInfo.HasBoss)
				{
					string fase = "fase 2 = chefe Megamix (o único no jogo hoje); fase 1 (chefe S1) ainda não portada - R5";
					if (fpInfo.BossFixed)
					{
						int bx = fpInfo.BossX - camera.X, by = fpInfo.BossY - camera.Y, rr = (int)(20 * k);
						using (Pen p = new Pen(Color.Red, 3 * k))
						{
							g.DrawEllipse(p, bx - rr, by - rr, rr * 2, rr * 2);
							g.DrawLine(p, bx - rr * 2, by, bx + rr * 2, by);
							g.DrawLine(p, bx, by - rr * 2, bx, by + rr * 2);
						}
						FpTexto(g, "CHEFE tipo $" + fpInfo.BossId.ToString("X2") + " - começa em X=" + FpFmt(fpInfo.BossX) + " Y=" + FpFmt(fpInfo.BossY), f, Brushes.Red, bx + rr + 4 * k, by - 16 * k);
						FpTexto(g, fase, f, Brushes.White, bx + rr + 4 * k, by);
					}
					else
					{
						FpTexto(g, "CHEFE tipo $" + fpInfo.BossId.ToString("X2") + ": sem posição fixa ($FFFF) - aparece pelo roteiro da fase. " + fase, f, Brushes.Red, 4 * k, ty);
					}
				}
			}
		}

		void FpAbrirEditor() { FpAbrirEditor(true); }

		Form FpAbrirEditor(bool modal)
		{
			if (fpInfo == null) return null;
			FpInfo fi = fpInfo;
			Form f = new Form() { Text = "Fusion Port - limites da câmera e chefe: " + fi.Section, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Font = new Font("Segoe UI", 9) };
			TableLayoutPanel t = new TableLayoutPanel() { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(10) };
			Func<string, string, bool, TextBox> campo = (rot, val, on) =>
			{
				t.Controls.Add(new Label() { Text = rot, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 3, 3) });
				TextBox tb = new TextBox() { Text = val, Width = 90, Enabled = on };
				t.Controls.Add(tb);
				return tb;
			};
			Action<string> titulo = (s) => { Label l = new Label() { Text = s, AutoSize = true, Font = new Font("Segoe UI", 9, FontStyle.Bold), Margin = new Padding(3, 10, 3, 3), MaximumSize = new Size(520, 0) }; t.Controls.Add(l); t.SetColumnSpan(l, 2); };
			titulo(fi.HasSize ? "Limites da câmera (" + fi.SizeSlot + ") - grava em " + fi.SizeFile : "Limites da câmera: não mapeados para esta fase");
			TextBox l1 = campo("Esquerda (X mínimo da câmera)", FpFmt(fi.Left), fi.HasSize);
			TextBox r1 = campo("Direita (X máximo da câmera)", FpFmt(fi.Right), fi.HasSize);
			TextBox t1 = campo("Topo (Y mínimo da câmera)", FpFmt(fi.Top), fi.HasSize);
			TextBox b1 = campo("Baixo (Y máximo da câmera)", FpFmt(fi.Bottom), fi.HasSize);
			titulo("A tela mostra +320 px à direita e +224 px abaixo do canto da câmera. O código do chefe (DLE) ainda pode travar a câmera na arena durante a luta.");
			titulo(fi.HasBoss ? "Chefe - grava em " + fi.BossFile : "Chefe: esta fase não tem linha de chefe");
			TextBox id1 = campo("Tipo do chefe (id na tabela Megamix)", "$" + fi.BossId.ToString("X2"), fi.HasBoss);
			TextBox x1 = campo("Começa em X ($FFFF = automático)", FpFmt(fi.BossX), fi.HasBoss);
			TextBox y1 = campo("Começa em Y ($FFFF = automático)", FpFmt(fi.BossY), fi.HasBoss);
			titulo("Fase do chefe: 2 (chefe Megamix) - é a única que existe no jogo hoje. A fase 1 (chefe do Sonic 1 antes do Megamix) ainda não foi portada (item R5); quando for, a escolha aparece aqui.");
			FlowLayoutPanel bt = new FlowLayoutPanel() { AutoSize = true, Anchor = AnchorStyles.Right };
			Button ok = new Button() { Text = "Salvar nas fontes", AutoSize = true };
			Button can = new Button() { Text = "Cancelar", AutoSize = true, DialogResult = DialogResult.Cancel };
			bt.Controls.Add(ok); bt.Controls.Add(can);
			t.Controls.Add(bt); t.SetColumnSpan(bt, 2);
			f.Controls.Add(t);
			f.CancelButton = can;
			ok.Click += (s, e) =>
			{
				try
				{
					var msgs = new List<string>();
					if (fi.HasSize)
					{
						int l = FpParse(l1.Text), r = FpParse(r1.Text), tp = FpParse(t1.Text), b = FpParse(b1.Text);
						if (l < 0 || r < l || r > 0xFFFF || tp < -0x8000 || b < tp || b > 0xFFFF) throw new Exception("Limites inválidos (precisa esquerda <= direita, topo <= baixo, até $FFFF).");
						if (l != fi.Left || r != fi.Right || tp != fi.Top || b != fi.Bottom) msgs.Add(FpGravarLimites(fi, l, r, tp, b).Trim());
					}
					if (fi.HasBoss)
					{
						int id = FpParse(id1.Text), x = FpParse(x1.Text), y = FpParse(y1.Text);
						if (id < 0 || id > 0xFF || x < 0 || x > 0xFFFF || y < 0 || y > 0xFFFF) throw new Exception("Chefe inválido (tipo até $FF, X/Y até $FFFF).");
						if (id != fi.BossId || x != fi.BossX || y != fi.BossY) msgs.Add(FpGravarChefe(fi, id, x, y).Trim());
					}
					FpAposCarregarSoDados();
					f.DialogResult = DialogResult.OK;
					f.Close();
					if (modal)
						MessageBox.Show(this, msgs.Count == 0 ? "Nada mudou." : "Gravado (cópia anterior em .antes-sonlvl):\n\n" + string.Join("\n", msgs) + "\n\nUse Build and Run (F5) para testar no jogo.", "Fusion Port", MessageBoxButtons.OK, MessageBoxIcon.Information);
				}
				catch (Exception ex)
				{
					MessageBox.Show(f, ex.Message, "Fusion Port", MessageBoxButtons.OK, MessageBoxIcon.Warning);
				}
			};
			if (modal) { f.ShowDialog(this); f.Dispose(); return null; }
			f.StartPosition = FormStartPosition.Manual;
			if (fpProvaDir != null) { f.Opacity = 0; f.ShowInTaskbar = false; }
			f.Show(this);
			f.Location = new Point(Left + 80, Top + 120);
			return f;
		}

		void FpAposCarregarSoDados()
		{
			fpInfo = FpCarregar(fpIniDir, fpLevelKey);
			DrawLevel();
		}

		// ---------- modo prova (linha de comando) ----------
		// SonLVL.exe <ini> --fp-prova "<fase>" <pasta-saida>
		//   carrega a fase, tira prints (visão geral 1/8x, chefe 1x, editor), testa gravar/voltar e sai.
		// SonLVL.exe <ini> --fp-limites "<fase>" L R T B   (grava limites e sai; para teste no jogo/restaurar)
		string fpProvaKey, fpProvaDir;

		void FpInicio()
		{
			string[] a = Program.Arguments;
			if (a.Length > 0) fpIniDir = Path.GetDirectoryName(Path.GetFullPath(a[0]));
			if (a.Length >= 7 && a[1] == "--fp-limites")
			{
				int code = 0;
				try
				{
					FpInfo fi = FpCarregar(fpIniDir, a[2]);
					string antes = File.ReadAllLines(fi.SizeFile)[fi.SizeLine].Trim();
					string novo = FpGravarLimites(fi, FpParse(a[3]), FpParse(a[4]), FpParse(a[5]), FpParse(a[6])).Trim();
					File.WriteAllText(Path.Combine(fpIniDir, "fp-limites-ultimo.log"), "antes: " + antes + "\r\ndepois: " + novo + "\r\n");
				}
				catch (Exception ex) { File.WriteAllText(Path.Combine(fpIniDir, "fp-limites-ultimo.log"), "ERRO " + ex); code = 1; }
				Environment.Exit(code);
			}
			if (a.Length >= 4 && a[1] == "--fp-prova")
			{
				fpProvaKey = a[2]; fpProvaDir = a[3];
				Directory.CreateDirectory(fpProvaDir);
				Opacity = 0; ShowInTaskbar = false; // invisivel: nao atrapalha quem usa o PC
				Shown += (s, e) =>
				{
					if (levelMenuItems != null && levelMenuItems.ContainsKey(fpProvaKey))
						LevelToolStripMenuItem_Clicked(levelMenuItems[fpProvaKey], EventArgs.Empty);
					else { File.WriteAllText(Path.Combine(fpProvaDir, "prova.log"), "fase nao encontrada: " + fpProvaKey); Environment.Exit(2); }
				};
			}
		}

		// desenha a fase inteira (ou um pedaco) com a camada de limites/chefe, sem capturar a tela
		void FpSalvarFase(string nome, Rectangle area, double escala)
		{
			GC.Collect();
			BitmapBits bits = LevelData.DrawForeground(area, true, false, false, true, true, false, false, false);
			using (Bitmap b8 = bits.ToBitmap(LevelImgPalette))
			using (Bitmap outb = new Bitmap((int)(area.Width * escala), (int)(area.Height * escala)))
			{
				using (Graphics g = Graphics.FromImage(outb))
				{
					g.InterpolationMode = escala < 1 ? InterpolationMode.HighQualityBilinear : InterpolationMode.NearestNeighbor;
					g.PixelOffsetMode = PixelOffsetMode.Half;
					g.DrawImage(b8, new Rectangle(0, 0, outb.Width, outb.Height), 0, 0, b8.Width, b8.Height, GraphicsUnit.Pixel);
					g.ResetTransform();
					g.ScaleTransform((float)escala, (float)escala);
					g.SmoothingMode = SmoothingMode.AntiAlias;
					g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
					FpDesenharZ(g, area.Location, escala);
				}
				outb.Save(Path.Combine(fpProvaDir, nome), System.Drawing.Imaging.ImageFormat.Png);
			}
		}

		void FpSalvarForm(Form f, string nome)
		{
			using (Bitmap b = new Bitmap(f.Width, f.Height))
			{
				f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
				b.Save(Path.Combine(fpProvaDir, nome), System.Drawing.Imaging.ImageFormat.Png);
			}
		}

		void FpZoom(string txt)
		{
			foreach (ToolStripItem it in zoomToolStripMenuItem.DropDownItems)
				if (it is ToolStripMenuItem && it.Text == txt)
					zoomToolStripMenuItem_DropDownItemClicked(this, new ToolStripItemClickedEventArgs(it));
		}

		void FpProvaTirar()
		{
			fpProvaKey = null;
			var log = new List<string>();
			string sizeAntes = null, bossAntes = null;
			FpInfo fi = fpInfo;
			try
			{
				log.Add("fase: " + fpLevelKey + "  pasta INI: " + fpIniDir);
				if (fi == null) throw new Exception("fase sem entrada em " + FpMapaNome);
				log.Add(string.Format("limites ({0}) linha {1} de {2}: L={3} R={4} T={5} B={6}", fi.SizeSlot, fi.SizeLine + 1, fi.SizeFile, FpFmt(fi.Left), FpFmt(fi.Right), FpFmt(fi.Top), FpFmt(fi.Bottom)));
				log.Add(string.Format("chefe linha {0} de {1}: tipo ${2:X2} X={3} Y={4}", fi.BossLine + 1, fi.BossFile, fi.BossId, FpFmt(fi.BossX), FpFmt(fi.BossY)));
				Size lv = new Size(LevelData.FGSize.Width * LevelData.Level.ChunkWidth, LevelData.FGSize.Height * LevelData.Level.ChunkHeight);
				log.Add("tamanho da fase no SonLVL (px): " + lv.Width + "x" + lv.Height);
				Rectangle tudo = new Rectangle(0, 0, Math.Max(lv.Width, fi.Right + FpTelaL + 64), Math.Max(lv.Height, fi.Bottom + FpTelaA + 64));
				FpSalvarFase("1-visao-geral-limites-e-chefe.png", tudo, 0.25);
				if (fi.HasBoss && fi.BossFixed)
					FpSalvarFase("2-chefe-1x.png", new Rectangle(Math.Max(0, fi.BossX - 640), Math.Max(0, fi.BossY - 400), 1280, 720), 1);
				if (fi.HasSize)
					FpSalvarFase("3-canto-direito-baixo-1x.png", new Rectangle(Math.Max(0, fi.Right + FpTelaL - 900), Math.Max(0, fi.Bottom + FpTelaA - 500), 1280, 720), 1);
				// a mesma tela que o Victor ve no SonLVL (aba Objetos, zoom 1x, rolada ate o chefe): DrawLevel real
				if (fi.HasBoss && fi.BossFixed)
				{
					CurrentTab = Tab.Objects;
					FpZoom("1x");
					objectPanel.HScrollValue = Math.Max(0, fi.BossX - objectPanel.PanelWidth / 2);
					objectPanel.VScrollValue = Math.Max(0, fi.BossY - objectPanel.PanelHeight / 2);
					DrawLevel();
					if (LevelBmp != null) LevelBmp.Save(Path.Combine(fpProvaDir, "0-tela-do-editor-aba-objetos.png"), System.Drawing.Imaging.ImageFormat.Png);
					log.Add("tela do editor: painel " + objectPanel.PanelWidth + "x" + objectPanel.PanelHeight + " camera " + objectPanel.HScrollValue + "," + objectPanel.VScrollValue);
				}
				Form ed = FpAbrirEditor(false);
				Application.DoEvents();
				FpSalvarForm(ed, "4-editor.png");
				ed.Close();
				if (fi.HasSize)
				{
					sizeAntes = File.ReadAllText(fi.SizeFile);
					log.Add("grava teste: " + FpGravarLimites(fi, fi.Left, fi.Right - 0x800, fi.Top, fi.Bottom).Trim());
					if (fi.HasBoss && fi.BossFixed) { bossAntes = File.ReadAllText(fi.BossFile); log.Add("grava teste: " + FpGravarChefe(fi, fi.BossId, fi.BossX - 0x400, fi.BossY).Trim()); }
					fpInfo = FpCarregar(fpIniDir, fpLevelKey);
					log.Add(string.Format("relido da fonte: R={0} chefe X={1}", FpFmt(fpInfo.Right), FpFmt(fpInfo.BossX)));
					FpSalvarFase("5-depois-de-gravar-teste.png", tudo, 0.25);
				}
				log.Add("OK");
			}
			catch (Exception ex) { log.Add("ERRO " + ex); }
			finally
			{
				try
				{
					if (sizeAntes != null) { log.Add("volta: " + FpGravarLimites(fi, fi.Left, fi.Right, fi.Top, fi.Bottom).Trim()); File.Delete(fi.SizeFile + ".antes-sonlvl"); log.Add("fonte de limites identica ao original: " + (File.ReadAllText(fi.SizeFile) == sizeAntes)); }
					if (bossAntes != null) { log.Add("volta: " + FpGravarChefe(fi, fi.BossId, fi.BossX, fi.BossY).Trim()); File.Delete(fi.BossFile + ".antes-sonlvl"); log.Add("fonte do chefe identica ao original: " + (File.ReadAllText(fi.BossFile) == bossAntes)); }
				}
				catch (Exception ex) { log.Add("ERRO AO VOLTAR " + ex); }
				File.WriteAllLines(Path.Combine(fpProvaDir, "prova.log"), log.ToArray());
				Environment.Exit(0);
			}
		}
	}
}

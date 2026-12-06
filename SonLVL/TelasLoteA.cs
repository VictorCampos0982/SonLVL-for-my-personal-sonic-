// Fusion Port lote16b Lote A: Telas > "Ordem das fases" (asm-129\_inc\LevelOrder.asm) e
// "Title cards" (asm-129\_inc\TitleCardActs.asm + previa com Map_Card_L10 / Title Cards.nem).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using SonicRetro.SonLVL.API;

namespace SonicRetro.SonLVL.GUI
{
	public partial class TelasDialog
	{
		static readonly Encoding Lat1 = Encoding.GetEncoding(28591);
		static readonly string[] FpZona = { "Sunny Shores", "Misty Maze", "Dark Fortress", "Starry Night", "City Outskirts", "Metallic Base" };

		static string FpAtoNome(int z, int a)
		{
			if (z == 1 && a == 3) return "Metallic Base 3 (slot LZ4)";
			if (z == 5 && a == 2) return "The Final Fight (slot SBZ3)";
			return FpZona[z] + " " + (a + 1);
		}

		static readonly ushort[] OrdVal = {
			0x0000, 0x0001, 0x0002, 0x0003,
			0x0100, 0x0101, 0x0102, 0x0103,
			0x0200, 0x0201, 0x0202, 0x0203,
			0x0300, 0x0301, 0x0302, 0x0303,
			0x0400, 0x0401, 0x0402, 0x0403,
			0x0500, 0x0501, 0x0502, 0x0503
		};

		static string OrdNome(ushort v)
		{
			if (v == 0) return "Tela SEGA ($0000 - o S1 nao deixa Sunny Shores 1 como proxima)";
			int z = v >> 8, a = v & 3;
			if (z <= 5 && (v & 0xFC) == 0) return FpAtoNome(z, a) + "  ($" + v.ToString("X4") + ")";
			return "Valor $" + v.ToString("X4");
		}

		string OrderPath { get { return Path.Combine(root, "asm-129", "_inc", "LevelOrder.asm"); } }
		string CardsPath { get { return Path.Combine(root, "asm-129", "_inc", "TitleCardActs.asm"); } }
		ComboBox[] ordBox;

		static readonly Regex OrdRx = new Regex(@"^(\s*dc\.w\s+\$)([0-9A-Fa-f]{4})(.*)$");
		static readonly Regex CardRx = new Regex(@"^(\s*dc\.b\s+)\$([0-9A-Fa-f]{2}),\$([0-9A-Fa-f]{2}),\$([0-9A-Fa-f]{2}),\$([0-9A-Fa-f]{2})(.*)$");

		internal static List<int> FpLinhas(string[] lines, Regex rx, int max)
		{
			List<int> r = new List<int>();
			for (int i = 0; i < lines.Length && r.Count < max; i++)
				if (rx.IsMatch(lines[i])) r.Add(i);
			return r;
		}

		void BuildOrder()
		{
			string[] lines;
			try { lines = File.ReadAllLines(OrderPath, Lat1); }
			catch (Exception ex) { BuildNote("Ordem das fases", "Nao li " + OrderPath + ": " + ex.Message); return; }
			List<int> at = FpLinhas(lines, OrdRx, 24);
			if (at.Count != 24) { BuildNote("Ordem das fases", "LevelOrder.asm fora do formato (achei " + at.Count + " linhas dc.w $XXXX, esperava 24)."); return; }
			Panel scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
			ordBox = new ComboBox[24];
			for (int i = 0; i < 24; i++)
			{
				ushort v = Convert.ToUInt16(OrdRx.Match(lines[at[i]]).Groups[2].Value, 16);
				int row = i + i / 4;
				Label n = new Label { Text = FpAtoNome(i / 4, i % 4) + "  ->", Left = 8, Top = 10 + row * 26, Width = 240 };
				ComboBox c = new ComboBox { Left = 252, Top = 6 + row * 26, Width = 420, DropDownStyle = ComboBoxStyle.DropDownList };
				int pick = -1;
				for (int k = 0; k < OrdVal.Length; k++) { c.Items.Add(OrdNome(OrdVal[k])); if (OrdVal[k] == v) pick = k; }
				if (pick < 0) { c.Items.Add(OrdNome(v)); pick = c.Items.Count - 1; }
				c.SelectedIndex = pick; c.Tag = v;
				ordBox[i] = c;
				scroll.Controls.Add(n); scroll.Controls.Add(c);
			}
			Button save = new Button { Text = "Gravar ordem", Left = 690, Top = 8, Width = 140 };
			save.Click += (s, e) => SaveOrder();
			scroll.Controls.Add(save);
			host.Controls.Add(scroll);
			status.Text = "Proxima fase de cada ato no JOGO NORMAL (placa / capsula -> Got_NextLevel). Grava asm-129\\_inc\\LevelOrder.asm; depois Build e Rodar.";
		}

		internal static ushort OrdValue(ComboBox c)
		{
			return c.SelectedIndex < OrdVal.Length ? OrdVal[c.SelectedIndex] : (ushort)c.Tag;
		}

		void SaveOrder()
		{
			string[] lines = File.ReadAllLines(OrderPath, Lat1);
			List<int> at = FpLinhas(lines, OrdRx, 24);
			if (at.Count != 24) { status.Text = "LevelOrder.asm mudou de formato; nada gravado."; return; }
			for (int i = 0; i < 24; i++)
			{
				Match m = OrdRx.Match(lines[at[i]]);
				lines[at[i]] = m.Groups[1].Value + OrdValue(ordBox[i]).ToString("X4") + m.Groups[3].Value;
			}
			File.WriteAllLines(OrderPath, lines, Lat1);
			status.Text = "Ordem gravada em LevelOrder.asm. Rode Build e Rodar para o jogo usar.";
		}

		// ---------------- title cards ----------------
		static readonly int[] NameFr = { 0, 1, 2, 3, 4, 5, 6, 0xB };
		static readonly string[] NameTx = { "SUNNY SHORES", "MISTY MAZE", "DARK FORTRESS", "STARRY NIGHT", "CITY OUTSKIRTS", "METALLIC BASE", "(so ZONE)", "FINAL" };
		static readonly int[] ActFr = { 7, 8, 9, 0xC };
		static readonly string[] ActTx = { "ACT 1", "ACT 2", "ACT 3", "ACT 4 (digito do Victor)" };
		ComboBox[] cardName, cardAct, cardArt;
		NumericUpDown[] cardPos;
		List<string> artNames;
		Panel cardView;
		int cardSel;
		Dictionary<string, List<int[]>> cardMaps;
		List<string> cardFrames;
		byte[] cardArtBase;
		Color[] cardPal;

		static int FpIdx(int[] arr, int v) { for (int i = 0; i < arr.Length; i++) if (arr[i] == v) return i; return -1; }

		void BuildCards()
		{
			string[] lines;
			try { lines = File.ReadAllLines(CardsPath, Lat1); }
			catch (Exception ex) { BuildNote("Title cards", "Nao li " + CardsPath + ": " + ex.Message); return; }
			List<int> at = FpLinhas(lines, CardRx, 33);
			if (at.Count != 33) { BuildNote("Title cards", "TitleCardActs.asm fora do formato (achei " + at.Count + " linhas, esperava 33)."); return; }
			artNames = new List<string> { "0 - nenhuma" };
			bool inArt = false;
			foreach (string l in lines)
			{
				if (l.StartsWith("TitleCardArt:")) { inArt = true; continue; }
				if (l.StartsWith("TitleCardArt_End")) break;
				if (inArt && l.Contains("dc.w")) { int k = l.IndexOf(';'); artNames.Add(artNames.Count + " - " + (k >= 0 ? l.Substring(k + 1).Trim() : "arte")); }
			}
			if (ClientSize.Width < 1200) ClientSize = new Size(1200, Math.Max(ClientSize.Height, 680));
			Panel scroll = new Panel { Dock = DockStyle.Left, Width = 640, AutoScroll = true };
			int[] rows = new int[25];
			for (int i = 0; i < 24; i++) rows[i] = i;
			rows[24] = 32;
			cardName = new ComboBox[25]; cardAct = new ComboBox[25]; cardArt = new ComboBox[25]; cardPos = new NumericUpDown[25];
			for (int r = 0; r < 25; r++)
			{
				Match m = CardRx.Match(lines[at[rows[r]]]);
				int nm = Convert.ToInt32(m.Groups[2].Value, 16), ac = Convert.ToInt32(m.Groups[3].Value, 16);
				int ps = Convert.ToInt32(m.Groups[4].Value, 16), ar = Convert.ToInt32(m.Groups[5].Value, 16);
				string label = r < 24 ? FpAtoNome(r / 4, r % 4) : "Misty Maze 4";
				int y = 6 + r * 26;
				int row = r;
				Label n = new Label { Text = label, Left = 4, Top = y + 4, Width = 170 };
				cardName[r] = new ComboBox { Left = 176, Top = y, Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
				cardName[r].Items.AddRange(NameTx);
				int p = FpIdx(NameFr, nm); if (p < 0) { cardName[r].Items.Add("frame $" + nm.ToString("X")); p = cardName[r].Items.Count - 1; }
				cardName[r].SelectedIndex = p; cardName[r].Tag = nm;
				cardAct[r] = new ComboBox { Left = 320, Top = y, Width = 110, DropDownStyle = ComboBoxStyle.DropDownList };
				cardAct[r].Items.AddRange(ActTx);
				p = FpIdx(ActFr, ac); if (p < 0) { cardAct[r].Items.Add("frame $" + ac.ToString("X")); p = cardAct[r].Items.Count - 1; }
				cardAct[r].SelectedIndex = p; cardAct[r].Tag = ac;
				cardPos[r] = new NumericUpDown { Left = 434, Top = y, Width = 44, Minimum = 0, Maximum = 6, Value = Math.Min(6, ps) };
				cardArt[r] = new ComboBox { Left = 482, Top = y, Width = 136, DropDownStyle = ComboBoxStyle.DropDownList };
				foreach (string s in artNames) cardArt[r].Items.Add(s);
				cardArt[r].SelectedIndex = ar < artNames.Count ? ar : 0;
				EventHandler sel = (s, e) => { cardSel = row; cardView.Invalidate(); };
				cardName[r].SelectedIndexChanged += sel; cardAct[r].SelectedIndexChanged += sel; cardArt[r].SelectedIndexChanged += sel;
				cardName[r].Enter += sel; cardAct[r].Enter += sel; cardArt[r].Enter += sel; cardPos[r].Enter += sel;
				scroll.Controls.Add(n); scroll.Controls.Add(cardName[r]); scroll.Controls.Add(cardAct[r]); scroll.Controls.Add(cardPos[r]); scroll.Controls.Add(cardArt[r]);
			}
			Panel right = new Panel { Dock = DockStyle.Fill };
			Button save = new Button { Text = "Gravar title cards", Left = 8, Top = 8, Width = 160 };
			save.Click += (s, e) => SaveCards();
			cardView = new Panel { Left = 8, Top = 44, Width = 320, Height = 224, BackColor = Color.Black };
			cardView.Paint += CardView_Paint;
			Label hint = new Label { Left = 8, Top = 276, Width = 320, Height = 80, Text = "Previa 1:1 (aproximada) da linha escolhida: nome + ZONE + oval + numero, com a arte extra do ato. Colunas: nome, numero, posicao (Card_ConData), arte extra." };
			right.Controls.Add(save); right.Controls.Add(cardView); right.Controls.Add(hint);
			host.Controls.Add(right);
			host.Controls.Add(scroll);
			status.Text = "Title card de cada ato (jogo normal). Grava asm-129\\_inc\\TitleCardActs.asm; depois Build e Rodar.";
			LoadCardPreview();
		}

		void SaveCards()
		{
			string[] lines = File.ReadAllLines(CardsPath, Lat1);
			List<int> at = FpLinhas(lines, CardRx, 33);
			if (at.Count != 33) { status.Text = "TitleCardActs.asm mudou de formato; nada gravado."; return; }
			for (int r = 0; r < 25; r++)
			{
				int li = at[r < 24 ? r : 32];
				Match m = CardRx.Match(lines[li]);
				lines[li] = m.Groups[1].Value + "$" + CardNameVal(r).ToString("X2") + ",$" + CardActVal(r).ToString("X2") + ",$" +
					((int)cardPos[r].Value).ToString("X2") + ",$" + cardArt[r].SelectedIndex.ToString("X2") + m.Groups[6].Value;
			}
			File.WriteAllLines(CardsPath, lines, Lat1);
			status.Text = "Title cards gravados em TitleCardActs.asm. Rode Build e Rodar para o jogo usar.";
		}

		int CardNameVal(int r) { int i = cardName[r].SelectedIndex; return i < NameFr.Length ? NameFr[i] : (int)cardName[r].Tag; }
		int CardActVal(int r) { int i = cardAct[r].SelectedIndex; return i < ActFr.Length ? ActFr[i] : (int)cardAct[r].Tag; }

		void LoadCardPreview()
		{
			try
			{
				string a = Path.Combine(root, "asm-129");
				cardArtBase = Compression.Decompress(Path.Combine(a, "artnem", "Title Cards.nem"), CompressionType.Nemesis);
				byte[] pal = File.ReadAllBytes(Path.Combine(a, "palette", "Sonic.bin"));
				cardPal = new Color[16];
				for (int i = 0; i < 16; i++)
				{
					int w = (pal[i * 2] << 8) | pal[i * 2 + 1];
					cardPal[i] = Color.FromArgb(((w >> 1) & 7) * 36, ((w >> 5) & 7) * 36, ((w >> 9) & 7) * 36);
				}
				cardMaps = new Dictionary<string, List<int[]>>();
				cardFrames = new List<string>();
				string[] src = File.ReadAllLines(Path.Combine(a, "_incObj", "lote10 End Code.asm"), Lat1);
				bool tab = false; string cur = null;
				Regex ent = new Regex(@"mappingsTableEntry\.w\s+(\w+)");
				Regex pc = new Regex(@"spritePiece\s+(-?\$?-?[0-9A-Fa-f]+),\s*(-?\$?-?[0-9A-Fa-f]+),\s*(\d+),\s*(\d+),\s*\$?([0-9A-Fa-f]+),\s*(\d+),\s*(\d+)");
				foreach (string l in src)
				{
					if (l.StartsWith("Map_Card_L10:")) { tab = true; continue; }
					if (tab) { Match m = ent.Match(l); if (m.Success) { cardFrames.Add(m.Groups[1].Value); continue; } else if (l.Trim().Length > 0) tab = false; }
					Match h = Regex.Match(l, @"^(MC10_\w+):\s*spriteHeader");
					if (h.Success) { cur = h.Groups[1].Value; cardMaps[cur] = new List<int[]>(); continue; }
					if (cur != null && l.StartsWith(cur + "_End")) { cur = null; continue; }
					if (cur != null) { Match m = pc.Match(l); if (m.Success) cardMaps[cur].Add(new[] { FpNum(m.Groups[1].Value), FpNum(m.Groups[2].Value), int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value), Convert.ToInt32(m.Groups[5].Value, 16), int.Parse(m.Groups[6].Value), int.Parse(m.Groups[7].Value) }); }
				}
			}
			catch (Exception ex) { cardArtBase = null; status.Text = "Previa indisponivel: " + ex.Message; }
		}

		static int FpNum(string s)
		{
			bool neg = s.StartsWith("-"); s = s.TrimStart('-');
			int v = s.StartsWith("$") ? Convert.ToInt32(s.Substring(1), 16) : int.Parse(s);
			return neg ? -v : v;
		}

		byte[] CardArtFor(int artIdx)
		{
			byte[] art = (byte[])cardArtBase.Clone();
			if (artIdx <= 0) return art;
			string[] lines = File.ReadAllLines(CardsPath, Lat1);
			int n = 0; string lbl = null; int tile = 0;
			for (int i = 0; i < lines.Length; i++)
			{
				if (!lines[i].StartsWith("TitleCardArt:")) continue;
				for (int j = i + 1; j + 1 < lines.Length && !lines[j].StartsWith("TitleCardArt_End"); j++)
				{
					Match ml = Regex.Match(lines[j], @"dc\.l\s+(\w+)");
					if (!ml.Success) continue;
					if (++n != artIdx) continue;
					lbl = ml.Groups[1].Value;
					Match mt = Regex.Match(lines[j + 1], @"\+\$([0-9A-Fa-f]+)");
					if (mt.Success) tile = Convert.ToInt32(mt.Groups[1].Value, 16);
				}
			}
			if (lbl == null) return art;
			foreach (string l in lines)
			{
				Match mb = Regex.Match(l, "^" + lbl + @":\s*binclude\s+""([^""]+)""");
				if (!mb.Success) continue;
				byte[] extra = File.ReadAllBytes(Path.Combine(root, "asm-129", mb.Groups[1].Value.Replace('/', '\\')));
				if (art.Length < tile * 32 + extra.Length) Array.Resize(ref art, tile * 32 + extra.Length);
				Array.Copy(extra, 0, art, tile * 32, extra.Length);
			}
			return art;
		}

		void DrawCardFrame(Bitmap bmp, byte[] art, int frame, int ox, int oy)
		{
			if (frame < 0 || frame >= cardFrames.Count || !cardMaps.ContainsKey(cardFrames[frame])) return;
			foreach (int[] p in cardMaps[cardFrames[frame]])
			{
				int w = p[2], h = p[3];
				for (int tx = 0; tx < w; tx++)
					for (int ty = 0; ty < h; ty++)
					{
						int t = p[4] + tx * h + ty;
						int dx = p[5] != 0 ? (w - 1 - tx) : tx, dy = p[6] != 0 ? (h - 1 - ty) : ty;
						for (int y = 0; y < 8; y++)
							for (int x = 0; x < 8; x++)
							{
								int o = t * 32 + y * 4 + x / 2;
								if (o >= art.Length) continue;
								int c = (x & 1) == 0 ? art[o] >> 4 : art[o] & 15;
								if (c == 0) continue;
								int px = ox + p[0] + dx * 8 + (p[5] != 0 ? 7 - x : x), py = oy + p[1] + dy * 8 + (p[6] != 0 ? 7 - y : y);
								if (px >= 0 && py >= 0 && px < bmp.Width && py < bmp.Height) bmp.SetPixel(px, py, cardPal[c]);
							}
					}
			}
		}

		void CardView_Paint(object sender, PaintEventArgs e)
		{
			if (cardArtBase == null || cardFrames == null) return;
			int r = Math.Max(0, Math.Min(24, cardSel));
			using (Bitmap bmp = new Bitmap(320, 224))
			{
				using (Graphics g = Graphics.FromImage(bmp)) g.Clear(Color.Black);
				byte[] art = CardArtFor(cardArt[r].SelectedIndex);
				DrawCardFrame(bmp, art, CardNameVal(r), 160, 80);
				DrawCardFrame(bmp, art, 6, 192, 100);
				DrawCardFrame(bmp, art, 10, 236, 96);
				DrawCardFrame(bmp, art, CardActVal(r), 236, 106);
				e.Graphics.DrawImageUnscaled(bmp, 0, 0);
			}
		}

		// ---------- modo prova: SonLVL.exe --fp-telas <pasta> ----------
		// ordem: print, troca Dark Fortress 3<->4 (DFZ2->DFZ4, DFZ4->DFZ3), grava, rele, guarda a copia, volta, confere bytes;
		// title cards: print da previa de Sunny Shores 1 e Dark Fortress 4.
		public static TelasDialog FpProva(string dir)
		{
			Directory.CreateDirectory(dir);
			TelasDialog d = new TelasDialog();
			d.Opacity = 0; d.ShowInTaskbar = false;
			d.Shown += (s, e) => d.BeginInvoke(new Action(() => d.FpProvaRodar(dir)));
			return d;
		}

		void FpShot(string dir, string name)
		{
			Application.DoEvents();
			using (Bitmap b = new Bitmap(ClientSize.Width, ClientSize.Height)) { DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(Path.Combine(dir, name), System.Drawing.Imaging.ImageFormat.Png); }
		}

		void FpProvaRodar(string dir)
		{
			StringBuilder log = new StringBuilder();
			try
			{
				byte[] orig = File.ReadAllBytes(OrderPath);
				screens.SelectedIndex = 5; FpShot(dir, "1-ordem-antes.png");
				ushort a2 = OrdValue(ordBox[9]), a4 = OrdValue(ordBox[11]);
				log.AppendLine("antes: DFZ2->$" + a2.ToString("X4") + " DFZ3->$" + OrdValue(ordBox[10]).ToString("X4") + " DFZ4->$" + a4.ToString("X4"));
				ordBox[9].SelectedIndex = Array.IndexOf(OrdVal, (ushort)0x0203);
				ordBox[11].SelectedIndex = Array.IndexOf(OrdVal, (ushort)0x0202);
				SaveOrder();
				screens.SelectedIndex = 0; screens.SelectedIndex = 5; FpShot(dir, "2-ordem-trocada-relida.png");
				log.AppendLine("trocada e relida: DFZ2->$" + OrdValue(ordBox[9]).ToString("X4") + " DFZ3->$" + OrdValue(ordBox[10]).ToString("X4") + " DFZ4->$" + OrdValue(ordBox[11]).ToString("X4"));
				File.Copy(OrderPath, Path.Combine(dir, "LevelOrder-trocado.asm"), true);
				ordBox[9].SelectedIndex = Array.IndexOf(OrdVal, a2);
				ordBox[11].SelectedIndex = Array.IndexOf(OrdVal, a4);
				SaveOrder();
				byte[] back = File.ReadAllBytes(OrderPath);
				bool same = back.Length == orig.Length;
				for (int i = 0; same && i < back.Length; i++) same = back[i] == orig[i];
				log.AppendLine("voltou: arquivo identico ao original = " + same);
				if (!same) File.WriteAllBytes(OrderPath, orig);
				screens.SelectedIndex = 6;
				cardSel = 0; cardView.Invalidate(); FpShot(dir, "3-titlecard-ssz1.png");
				cardSel = 11; cardView.Invalidate(); FpShot(dir, "4-titlecard-dfz4.png");
				cardSel = 24; cardView.Invalidate(); FpShot(dir, "5-titlecard-mmz4.png");
				log.AppendLine("title cards: linhas lidas 25, arte extra: " + string.Join(" | ", artNames.ToArray()));
			}
			catch (Exception ex) { log.AppendLine("ERRO " + ex); }
			File.WriteAllText(Path.Combine(dir, "prova.log"), log.ToString());
			Close();
		}
	}
}

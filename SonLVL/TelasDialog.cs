using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using SonicRetro.SonLVL.API;

namespace SonicRetro.SonLVL.GUI
{
	public partial class TelasDialog : Form
	{
		const int Lines = 21;
		const int LineLen = 24;
		const int PtrAt = 0x3342;
		const int TextAt = 0x3574;
		const int TitleAt = 0x1EC6C;
		const int TitleLen = 0x114;
		const int TitleW = 34;
		const int TitleH = 22;
		const int CredAt = 0x17A9A;

		static readonly string[] CredNames = {
			"Staff", "Game plan", "Program", "Character", "Design",
			"Sound produce", "Sound program", "Thanks", "Presented by",
			"Try again", "Sonic Team presents"
		};

		static readonly Dictionary<byte, char> Letter = new Dictionary<byte, char>
		{
			{ 0x00, 'G' }, { 0x04, 'A' }, { 0x08, 'M' }, { 0x0E, 'E' }, { 0x12, 'P' },
			{ 0x16, 'L' }, { 0x1A, 'N' }, { 0x1E, 'C' }, { 0x22, 'R' }, { 0x26, 'O' },
			{ 0x2A, 'Y' }, { 0x2E, 'S' }, { 0x32, 'U' }, { 0x36, '2' }, { 0x3A, 'H' },
			{ 0x3E, 'T' }, { 0x46, 'I' }, { 0x5C, 'F' }
		};

		static readonly Dictionary<char, byte> TileOf = new Dictionary<char, byte>();

		readonly ListBox screens = new ListBox();
		readonly Panel host = new Panel();
		readonly Label status = new Label();
		readonly string root;
		readonly string telasDir;
		byte[] rom;

		TextBox[] lineText;
		ComboBox[] lineDest;
		ushort[] destValue;
		string[] destName;

		ListBox layers = new ListBox();
		ushort[] titleMap;
		byte[] titleBg;
		int titleX, titleY;
		bool destGuard;
		int[] lastPick;
		TextBox freeIds;
		byte[] ssGrid;
		int ssStage;
		int ssX, ssY;
		Panel ssView;
		NumericUpDown ssBlock;
		static readonly int[] SsAt = { 0x6D55C, 0x6D7D6, 0x6DBE8, 0x6DF44, 0x6E41E, 0x6E8CE };
		static readonly int[] SsSize = { 0x27A, 0x412, 0x35C, 0x4DA, 0x4B0, 0x2F2 };
		static readonly string[] SsFile = {
			"1.eni", "2.eni", "3.eni", "4.eni", "5 (REV01).eni", "6 (REV01).eni"
		};
		NumericUpDown titleTile;
		NumericUpDown posX;
		NumericUpDown posY;
		NumericUpDown framePick;
		Label chunkLabel;
		ListBox pieceList;
		bool placeLock;
		bool pieceLock;
		readonly Dictionary<string, int[]> layerPlace = new Dictionary<string, int[]>();
		readonly Dictionary<string, List<TitlePiece>> layerPieces = new Dictionary<string, List<TitlePiece>>();

		class TitlePiece
		{
			public int Chunk;
			public int X;
			public int Y;
		}
		Panel titleView;
		Bitmap titleShot;
		bool titleShotDirty = true;
		bool titleArtReady;
		string titleArtError;
		byte[] ghzArt, fgArt, sonicArt, tmArt, blockArt, chunkArt;
		int[] titleArgb;
		List<MappingsFrame> sonicMaps, psbMaps;
		const int ViewW = 40 * 8;
		const int ViewH = 28 * 8;

		TextBox[] credText;
		List<List<int>> credPieces;
		byte[] credBlob;
		int credEnd;

		public TelasDialog()
		{
			Text = "Telas";
			ClientSize = new Size(980, 640);
			StartPosition = FormStartPosition.CenterParent;
			root = FindRoot();
			telasDir = Path.Combine(root, "asm-129", "jogo", "telas");
			foreach (KeyValuePair<byte, char> kv in Letter)
				TileOf[kv.Value] = kv.Key;
			BuildDestinations();
			screens.Dock = DockStyle.Left;
			screens.Width = 180;
			screens.Items.AddRange(new object[] {
				"Seleção de fases", "Título", "Créditos", "Ending", "Special stage", "Ordem das fases", "Title cards"
			});
			screens.SelectedIndexChanged += (s, e) => ShowScreen();
			host.Dock = DockStyle.Fill;
			status.Dock = DockStyle.Bottom;
			status.Height = 44;
			Controls.Add(host);
			Controls.Add(screens);
			Controls.Add(status);
			LoadRom();
			screens.SelectedIndex = 0;
		}

		static string FindRoot()
		{
			string dir = Application.StartupPath;
			for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
			{
				if (File.Exists(Path.Combine(dir, "asm-129", "protegido", "s1built.base.bin")))
					return dir;
				dir = Path.GetDirectoryName(dir);
			}
			return Application.StartupPath;
		}

		void LoadRom()
		{
			string path = Path.Combine(root, "asm-129", "protegido", "s1built.base.bin");
			rom = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
		}

		void BuildDestinations()
		{
			destName = new[] {
				"Sunny Shores 1", "Sunny Shores 2", "Sunny Shores 3",
				"Dark Fortress 1", "Dark Fortress 2", "Dark Fortress 3",
				"City Outskirts 1", "City Outskirts 2", "City Outskirts 3",
				"Misty Maze 1", "Misty Maze 2", "Misty Maze 3",
				"Starry Night 1", "Starry Night 2", "Starry Night 3",
				"Metallic Base 1", "Metallic Base 2", "Metallic Base 3",
				"The Final Fight", "Special Stage", "Teste de som",
				"Ending bom", "Ending ruim"
			};
			destValue = new ushort[] {
				0x0000, 0x0001, 0x0002,
				0x0200, 0x0201, 0x0202,
				0x0400, 0x0401, 0x0402,
				0x0100, 0x0101, 0x0102,
				0x0300, 0x0301, 0x0302,
				0x0500, 0x0501, 0x0103,
				0x0502, 0x0700, 0x8000,
				0x0600, 0x0601
			};
		}

		void ShowScreen()
		{
			host.Controls.Clear();
			if (screens.SelectedIndex == 0) BuildSelect();
			else if (screens.SelectedIndex == 1) BuildTitle();
			else if (screens.SelectedIndex == 2) BuildCredits();
			else if (screens.SelectedIndex == 3) BuildNote(
				"Ending",
				"A fase Ending está na lista de fases do SonLVL, no fim da lista. Abra ela como as outras: o chão é levels\\ending.bin, o fundo é levels\\ghzbg.bin e os objetos são objpos\\ending.bin. Grave a fase e abra o JOGAR.bat. Ending bom = $0600, ending ruim = $0601.");
			else if (screens.SelectedIndex == 4) BuildSpecial();
			else if (screens.SelectedIndex == 5) BuildOrder();
			else BuildCards();
		}

		void BuildNote(string title, string body)
		{
			Label lab = new Label();
			lab.Dock = DockStyle.Fill;
			lab.Padding = new Padding(16);
			lab.Text = title + "\r\n\r\n" + body;
			host.Controls.Add(lab);
			status.Text = title;
		}

		void BuildSelect()
		{
			Panel scroll = new Panel();
			scroll.Dock = DockStyle.Fill;
			scroll.AutoScroll = true;
			lineText = new TextBox[Lines];
			lineDest = new ComboBox[Lines];
			lastPick = new int[Lines];
			destGuard = true;
			byte[] text = new byte[Lines * LineLen];
			ushort[] ptr = new ushort[Lines];
			ReadSelect(text, ptr);
			for (int i = 0; i < Lines; i++)
			{
				Label n = new Label();
				n.Text = (i + 1).ToString();
				n.Left = 8;
				n.Top = 8 + i * 28;
				n.Width = 24;
				lineText[i] = new TextBox();
				lineText[i].Left = 36;
				lineText[i].Top = 6 + i * 28;
				lineText[i].Width = 280;
				lineText[i].MaxLength = LineLen;
				lineText[i].CharacterCasing = CharacterCasing.Upper;
				lineText[i].Text = DecodeLine(text, i * LineLen);
				lineDest[i] = new ComboBox();
				lineDest[i].Left = 324;
				lineDest[i].Top = 6 + i * 28;
				lineDest[i].Width = 220;
				lineDest[i].DropDownStyle = ComboBoxStyle.DropDownList;
				for (int d = 0; d < destName.Length; d++)
					lineDest[i].Items.Add(destName[d]);
				int pick = IndexOfDest(ptr[i]);
				if (pick < 0)
				{
					lineDest[i].Items.Add("Valor $" + ptr[i].ToString("X4"));
					pick = lineDest[i].Items.Count - 1;
				}
				lineDest[i].SelectedIndex = pick;
				lineDest[i].Tag = ptr[i];
				lastPick[i] = pick;
				int row = i;
				lineDest[i].SelectedIndexChanged += (s, e) => GuardDest(row);
				scroll.Controls.Add(n);
				scroll.Controls.Add(lineText[i]);
				scroll.Controls.Add(lineDest[i]);
			}
			Button save = new Button();
			save.Text = "Gravar seleção";
			save.Left = 560;
			save.Top = 8;
			save.Width = 140;
			save.Click += (s, e) => SaveSelect();
			scroll.Controls.Add(save);
			freeIds = new TextBox();
			freeIds.Dock = DockStyle.Bottom;
			freeIds.Multiline = true;
			freeIds.Height = 72;
			freeIds.ReadOnly = true;
			freeIds.ScrollBars = ScrollBars.Vertical;
			host.Controls.Add(freeIds);
			host.Controls.Add(scroll);
			destGuard = false;
			RefreshFree();
			status.Text = "Cada linha tem o texto e a fase. Um id já usado em outra linha não entra. O menu do jogo desenha 21 linhas: para uma fase nova, aponte uma linha existente para um id livre e grave.";
		}

		void GuardDest(int row)
		{
			if (destGuard || lineDest == null || row < 0 || row >= lineDest.Length)
				return;
			ushort dest = DestOf(lineDest[row]);
			for (int j = 0; j < lineDest.Length; j++)
			{
				if (j == row)
					continue;
				if (DestOf(lineDest[j]) != dest)
					continue;
				destGuard = true;
				lineDest[row].SelectedIndex = lastPick[row];
				destGuard = false;
				status.Text = "O id $" + dest.ToString("X4") + " já está na linha " + (j + 1) + ".";
				return;
			}
			lastPick[row] = lineDest[row].SelectedIndex;
			lineDest[row].Tag = dest;
			RefreshFree();
		}

		void RefreshFree()
		{
			if (freeIds == null || lineDest == null)
				return;
			HashSet<ushort> used = new HashSet<ushort>();
			for (int i = 0; i < lineDest.Length; i++)
				used.Add(DestOf(lineDest[i]));
			StringBuilder free = new StringBuilder();
			free.Append("Ids livres: ");
			for (int zone = 0; zone < 8; zone++)
				for (int act = 0; act < 4; act++)
				{
					ushort id = (ushort)((zone << 8) | act);
					if (used.Contains(id))
						continue;
					if (free.Length > 12)
						free.Append(", ");
					free.Append(NameOf(id));
					free.Append(" $");
					free.Append(id.ToString("X4"));
				}
			freeIds.Text = free.ToString();
		}

		string NameOf(ushort id)
		{
			int at = IndexOfDest(id);
			if (at >= 0)
				return destName[at];
			return "Zona " + (id >> 8) + " ato " + ((id & 0xFF) + 1);
		}

		int IndexOfDest(ushort value)
		{
			for (int i = 0; i < destValue.Length; i++)
				if (destValue[i] == value)
					return i;
			return -1;
		}

		void ReadSelect(byte[] text, ushort[] ptr)
		{
			string path = Path.Combine(telasDir, "selecao.bin");
			if (File.Exists(path))
			{
				byte[] file = File.ReadAllBytes(path);
				if (file.Length == 4 + Lines * 2 + Lines * LineLen && file[0] == (byte)'S')
				{
					for (int i = 0; i < Lines; i++)
					{
						ptr[i] = (ushort)((file[4 + i * 2] << 8) | file[5 + i * 2]);
						Array.Copy(file, 4 + Lines * 2 + i * LineLen, text, i * LineLen, LineLen);
					}
					return;
				}
			}
			if (rom.Length > TextAt + text.Length)
			{
				Array.Copy(rom, TextAt, text, 0, text.Length);
				for (int i = 0; i < Lines; i++)
					ptr[i] = (ushort)((rom[PtrAt + i * 2] << 8) | rom[PtrAt + i * 2 + 1]);
			}
		}

		static string DecodeLine(byte[] text, int at)
		{
			char[] chars = new char[LineLen];
			for (int i = 0; i < LineLen; i++)
				chars[i] = DecodeChar(text[at + i]);
			return new string(chars).TrimEnd();
		}

		static char DecodeChar(byte b)
		{
			if (b == 0xFF) return ' ';
			if (b <= 9) return (char)('0' + b);
			if (b == 0x0A) return '$';
			if (b == 0x0B) return '-';
			if (b == 0x0C) return '=';
			if (b == 0x0D) return '>';
			if (b == 0x0F) return 'Y';
			if (b == 0x10) return 'Z';
			if (b >= 0x11 && b <= 0x28) return (char)('A' + (b - 0x11));
			return ' ';
		}

		static byte EncodeChar(char c)
		{
			if (c == ' ') return 0xFF;
			if (c >= '0' && c <= '9') return (byte)(c - '0');
			if (c == '$') return 0x0A;
			if (c == '-') return 0x0B;
			if (c == '=') return 0x0C;
			if (c == '>') return 0x0D;
			if (c == 'Y') return 0x0F;
			if (c == 'Z') return 0x10;
			if (c >= 'A' && c <= 'X') return (byte)(0x11 + (c - 'A'));
			return 0xFF;
		}

		void SaveSelect()
		{
			byte[] file = new byte[4 + Lines * 2 + Lines * LineLen];
			file[0] = (byte)'S'; file[1] = (byte)'E'; file[2] = (byte)'L'; file[3] = (byte)'1';
			for (int i = 0; i < Lines; i++)
			{
				ushort dest = DestOf(lineDest[i]);
				file[4 + i * 2] = (byte)(dest >> 8);
				file[5 + i * 2] = (byte)dest;
				string text = (lineText[i].Text ?? "").ToUpperInvariant();
				if (text.Length > LineLen) text = text.Substring(0, LineLen);
				for (int c = 0; c < LineLen; c++)
					file[4 + Lines * 2 + i * LineLen + c] = c < text.Length ? EncodeChar(text[c]) : (byte)0xFF;
			}
			Directory.CreateDirectory(telasDir);
			File.WriteAllBytes(Path.Combine(telasDir, "selecao.bin"), file);
			status.Text = "Seleção gravada. Abra o JOGAR.bat para ela entrar no jogo.";
		}

		ushort DestOf(ComboBox box)
		{
			if (box.SelectedIndex >= 0 && box.SelectedIndex < destValue.Length)
				return destValue[box.SelectedIndex];
			return (ushort)box.Tag;
		}

		void BuildTitle()
		{
			Button up = new Button();
			up.Text = "Subir";
			up.Dock = DockStyle.Bottom;
			up.Click += (s, e) => MoveLayer(-1);
			Button down = new Button();
			down.Text = "Descer";
			down.Dock = DockStyle.Bottom;
			down.Click += (s, e) => MoveLayer(1);
			Button addLayer = new Button();
			addLayer.Text = "Nova camada";
			addLayer.Dock = DockStyle.Top;
			addLayer.Click += (s, e) => AddDrawLayer();
			Button delLayer = new Button();
			delLayer.Text = "Apagar camada";
			delLayer.Dock = DockStyle.Top;
			delLayer.Click += (s, e) => RemoveDrawLayer();
			Panel side = new Panel();
			side.Dock = DockStyle.Left;
			side.Width = 180;
			if (layers.Parent != null)
				layers.Parent.Controls.Remove(layers);
			layers.Items.Clear();
			layers.Dock = DockStyle.Fill;
			side.Controls.Add(layers);
			side.Controls.Add(delLayer);
			side.Controls.Add(addLayer);
			side.Controls.Add(up);
			side.Controls.Add(down);
			layers.Items.AddRange(new object[] { "Fundo", "Emblema", "Sonic", "Press Start", "TM" });
			ApplySavedLayers();
			titleView = new Panel();
			titleView.Dock = DockStyle.Fill;
			titleView.AutoScroll = true;
			titleView.Paint += TitleView_Paint;
			titleView.MouseDown += TitleView_MouseDown;
			titleTile = new NumericUpDown();
			titleTile.Maximum = 2047;
			titleTile.Width = 80;
			titleTile.ValueChanged += (s, e) =>
			{
				if (titleTileLock)
					return;
				if (FundoSelected() && titleBg != null && titleBg.Length >= 34)
				{
					int cell = 2 + titleX;
					if (cell >= 2 && cell < 34)
						titleBg[cell] = (byte)titleTile.Value;
					titleShotDirty = true;
					titleView.Invalidate();
					return;
				}
				if (titleMap == null) return;
				int i = titleY * TitleW + titleX;
				if (i < 0 || i >= titleMap.Length) return;
				titleMap[i] = (ushort)((titleMap[i] & 0xF800) | ((int)titleTile.Value & 0x7FF));
				titleShotDirty = true;
				titleView.Invalidate();
			};
			layers.SelectedIndexChanged -= TitleLayerChanged;
			layers.SelectedIndexChanged += TitleLayerChanged;
			Button save = new Button();
			save.Text = "Gravar título";
			save.Left = 100;
			save.Width = 140;
			save.Click += (s, e) => SaveTitle();
			posX = new NumericUpDown();
			posY = new NumericUpDown();
			framePick = new NumericUpDown();
			foreach (NumericUpDown box in new[] { posX, posY })
			{
				box.Minimum = -512;
				box.Maximum = 512;
				box.Width = 64;
				box.Top = 32;
			}
			posX.Left = 24;
			posY.Left = 120;
			framePick.Left = 220;
			framePick.Top = 32;
			framePick.Width = 64;
			framePick.Maximum = 255;
			Label lx = new Label();
			lx.Text = "X";
			lx.Left = 4;
			lx.Top = 34;
			lx.Width = 18;
			Label ly = new Label();
			ly.Text = "Y";
			ly.Left = 100;
			ly.Top = 34;
			ly.Width = 18;
			chunkLabel = new Label();
			chunkLabel.Text = "Quadro";
			chunkLabel.Left = 190;
			chunkLabel.Top = 34;
			chunkLabel.AutoSize = true;
			Button addPiece = new Button();
			addPiece.Text = "Ver chunks";
			addPiece.Left = 290;
			addPiece.Top = 30;
			addPiece.Width = 90;
			addPiece.Click += (s, ev) => PickAndAdd();
			Button delPiece = new Button();
			delPiece.Text = "Apagar";
			delPiece.Left = 384;
			delPiece.Top = 30;
			delPiece.Width = 70;
			delPiece.Click += (s, ev) => RemovePiece();
			pieceList = new ListBox();
			pieceList.Left = 460;
			pieceList.Top = 4;
			pieceList.Width = 220;
			pieceList.Height = 52;
			pieceList.SelectedIndexChanged += (s, ev) => SelectPiece();
			posX.ValueChanged += (s, e) => PlaceChanged();
			posY.ValueChanged += (s, e) => PlaceChanged();
			framePick.ValueChanged += (s, e) => PlaceChanged();
			Panel top = new Panel();
			top.Dock = DockStyle.Top;
			top.Height = 60;
			top.Controls.Add(titleTile);
			top.Controls.Add(save);
			top.Controls.Add(lx);
			top.Controls.Add(ly);
			top.Controls.Add(chunkLabel);
			top.Controls.Add(posX);
			top.Controls.Add(posY);
			top.Controls.Add(framePick);
			top.Controls.Add(addPiece);
			top.Controls.Add(delPiece);
			top.Controls.Add(pieceList);
			host.Controls.Add(titleView);
			host.Controls.Add(top);
			host.Controls.Add(side);
			LoadTitle();
			layers.SelectedIndex = 0;
			status.Text = "Ver chunks abre as artes da Tela de título. Clique uma para colocar. X e Y posicionam. Apagar tira a arte. Apagar camada tira o Desenho.";
		}

		void MoveLayer(int dir)
		{
			int i = layers.SelectedIndex;
			int j = i + dir;
			if (i < 0 || j < 0 || j >= layers.Items.Count) return;
			object item = layers.Items[i];
			layers.Items.RemoveAt(i);
			layers.Items.Insert(j, item);
			layers.SelectedIndex = j;
			titleShotDirty = true;
			SaveLayerOrder();
			titleView.Invalidate();
		}

		static readonly string[] TitleLayers = { "Fundo", "Emblema", "Sonic", "Press Start", "TM" };

		int[] DefaultPlace(string name)
		{
			if (name == "Emblema") return new[] { 24, 32, -1 };
			if (name == "Sonic") return new[] { 0x70, 0x16, 7 };
			if (name == "Press Start") return new[] { 0x50, 0xB0, 1 };
			if (name == "TM") return new[] { 0xF0, 0x78, 3 };
			if (name.StartsWith("Desenho ")) return new[] { 16, 16, 1 };
			return new[] { 0, 0, -1 };
		}

		int[] PlaceOf(string name)
		{
			int[] got;
			if (layerPlace.TryGetValue(name, out got) && got != null && got.Length >= 3)
				return got;
			int[] made = DefaultPlace(name);
			layerPlace[name] = made;
			return made;
		}

		void ApplySavedLayers()
		{
			string path = Path.Combine(telasDir, "titulo-camadas.txt");
			if (!File.Exists(path))
				return;
			string[] lines = File.ReadAllLines(path);
			List<string> names = new List<string>();
			foreach (string raw in lines)
			{
				if (string.IsNullOrWhiteSpace(raw))
					continue;
				string[] part = raw.Split('\t');
				string name = part[0].Trim();
				if (name.Length == 0 || names.Contains(name))
					continue;
				int[] place = DefaultPlace(name);
				if (part.Length >= 3)
				{
					int x, y;
					if (int.TryParse(part[1], out x) && int.TryParse(part[2], out y))
					{
						place[0] = x;
						place[1] = y;
					}
				}
				if (part.Length >= 4)
				{
					int extra;
					if (int.TryParse(part[3], out extra))
						place[2] = extra;
				}
				layerPlace[name] = place;
				if (part.Length >= 5)
					layerPieces[name] = ParsePieces(part[4]);
				else if (name.StartsWith("Desenho ") && place[2] > 0)
					layerPieces[name] = new List<TitlePiece> { new TitlePiece { Chunk = place[2], X = place[0], Y = place[1] } };
				names.Add(name);
			}
			foreach (string required in TitleLayers)
				if (!names.Contains(required))
					names.Add(required);
			if (names.Count == 0)
				return;
			layers.Items.Clear();
			layers.Items.AddRange(names.ToArray());
		}

		void SaveLayerOrder()
		{
			if (layers.Items.Count == 0)
				return;
			Directory.CreateDirectory(telasDir);
			string[] lines = new string[layers.Items.Count];
			for (int i = 0; i < lines.Length; i++)
			{
				string name = layers.Items[i].ToString();
				int[] place = PlaceOf(name);
				string pieces = "";
				List<TitlePiece> list;
				if (layerPieces.TryGetValue(name, out list) && list.Count > 0)
				{
					string[] bits = new string[list.Count];
					for (int p = 0; p < list.Count; p++)
						bits[p] = list[p].Chunk + "," + list[p].X + "," + list[p].Y;
					pieces = string.Join(";", bits);
				}
				lines[i] = name + "\t" + place[0] + "\t" + place[1] + "\t" + place[2] + "\t" + pieces;
			}
			File.WriteAllLines(Path.Combine(telasDir, "titulo-camadas.txt"), lines);
		}

		void ShowPlace()
		{
			if (posX == null || layers.SelectedItem == null)
				return;
			int[] place = PlaceOf(layers.SelectedItem.ToString());
			placeLock = true;
			posX.Value = Math.Max(posX.Minimum, Math.Min(posX.Maximum, place[0]));
			posY.Value = Math.Max(posY.Minimum, Math.Min(posY.Maximum, place[1]));
			int extra = place[2] < 0 ? 0 : place[2];
			if (extra > framePick.Maximum)
				extra = (int)framePick.Maximum;
			framePick.Value = extra;
			string selected = layers.SelectedItem.ToString();
			bool drawLayer = selected.StartsWith("Desenho ");
			framePick.Enabled = selected != "Fundo" && selected != "Emblema";
			if (chunkLabel != null)
				chunkLabel.Text = drawLayer ? "Chunk" : "Quadro";
			placeLock = false;
			ShowPieces();
		}

		List<TitlePiece> ParsePieces(string text)
		{
			List<TitlePiece> list = new List<TitlePiece>();
			if (string.IsNullOrWhiteSpace(text))
				return list;
			foreach (string item in text.Split(';'))
			{
				string[] bit = item.Split(',');
				int chunk, x, y;
				if (bit.Length == 3 && int.TryParse(bit[0], out chunk) && int.TryParse(bit[1], out x) && int.TryParse(bit[2], out y))
					list.Add(new TitlePiece { Chunk = chunk, X = x, Y = y });
			}
			return list;
		}

		List<TitlePiece> PiecesOf(string name)
		{
			List<TitlePiece> list;
			if (!layerPieces.TryGetValue(name, out list))
			{
				list = new List<TitlePiece>();
				layerPieces[name] = list;
			}
			return list;
		}

		void ShowPieces()
		{
			if (pieceList == null || layers.SelectedItem == null)
				return;
			pieceLock = true;
			pieceList.Items.Clear();
			string name = layers.SelectedItem.ToString();
			if (!name.StartsWith("Desenho "))
			{
				pieceList.Items.Add("X e Y movem esta camada");
				pieceLock = false;
				return;
			}
			List<TitlePiece> list = PiecesOf(name);
			for (int i = 0; i < list.Count; i++)
				pieceList.Items.Add("Chunk " + list[i].Chunk + "  X " + list[i].X + "  Y " + list[i].Y);
			if (list.Count == 0)
				pieceList.Items.Add("Ver chunks escolhe a arte");
			pieceLock = false;
		}

		void PickAndAdd()
		{
			if (layers.SelectedItem == null || !layers.SelectedItem.ToString().StartsWith("Desenho "))
			{
				status.Text = "Selecione um Desenho. Ver chunks mostra as artes da Tela de título.";
				return;
			}
			int chunk = PickChunk();
			if (chunk < 0)
				return;
			string name = layers.SelectedItem.ToString();
			TitlePiece piece = new TitlePiece { Chunk = chunk, X = (int)posX.Value, Y = (int)posY.Value };
			PiecesOf(name).Add(piece);
			titleShotDirty = true;
			SaveLayerOrder();
			ShowPieces();
			pieceList.SelectedIndex = pieceList.Items.Count - 1;
			status.Text = "Chunk " + chunk + " entrou. Mude X e Y para posicionar.";
			if (titleView != null)
				titleView.Invalidate();
		}

		void RemovePiece()
		{
			if (layers.SelectedItem == null || pieceList == null || pieceList.SelectedIndex < 0)
				return;
			string name = layers.SelectedItem.ToString();
			List<TitlePiece> list = PiecesOf(name);
			if (pieceList.SelectedIndex >= list.Count)
				return;
			list.RemoveAt(pieceList.SelectedIndex);
			titleShotDirty = true;
			SaveLayerOrder();
			ShowPieces();
			if (titleView != null)
				titleView.Invalidate();
		}

		void RemoveDrawLayer()
		{
			if (layers.SelectedItem == null)
				return;
			string name = layers.SelectedItem.ToString();
			if (Array.IndexOf(TitleLayers, name) >= 0)
			{
				status.Text = "Fundo, emblema, Sonic, Press Start e TM ficam. Apague um Desenho.";
				return;
			}
			int index = layers.SelectedIndex;
			layers.Items.RemoveAt(index);
			layerPieces.Remove(name);
			layerPlace.Remove(name);
			if (layers.Items.Count > 0)
				layers.SelectedIndex = Math.Min(index, layers.Items.Count - 1);
			titleShotDirty = true;
			SaveLayerOrder();
			if (titleView != null)
				titleView.Invalidate();
		}

		int PickChunk()
		{
			EnsureTitleArt();
			string dir = Path.Combine(root, "asm-129", "lote15", "titulo");
			string tilePath = Path.Combine(dir, "tiles.unc");
			string blockPath = Path.Combine(dir, "blocks.unc");
			string chunkPath = Path.Combine(dir, "chunks.unc");
			if (!File.Exists(tilePath) || !File.Exists(blockPath) || !File.Exists(chunkPath))
			{
				status.Text = "A fase Tela de título ainda não tem chunks.";
				return -1;
			}
			byte[] tiles = File.ReadAllBytes(tilePath);
			byte[] blocks = File.ReadAllBytes(blockPath);
			byte[] chunks = File.ReadAllBytes(chunkPath);
			int chosen = -1;
			using (Form dlg = new Form())
			{
				dlg.Text = "Chunks da Tela de título";
				dlg.ClientSize = new Size(740, 520);
				dlg.StartPosition = FormStartPosition.CenterParent;
				FlowLayoutPanel flow = new FlowLayoutPanel();
				flow.Dock = DockStyle.Fill;
				flow.AutoScroll = true;
				flow.WrapContents = true;
				int count = chunks.Length / 512;
				for (int i = 0; i < count; i++)
				{
					if (!ChunkHasArt(chunks, i))
						continue;
					int editor = i + 1;
					Bitmap thumb = ChunkThumb(tiles, blocks, chunks, i);
					Panel card = new Panel();
					card.Width = 88;
					card.Height = 104;
					PictureBox pic = new PictureBox();
					pic.Image = thumb;
					pic.SizeMode = PictureBoxSizeMode.Zoom;
					pic.Width = 80;
					pic.Height = 80;
					pic.Location = new Point(4, 2);
					Label lab = new Label();
					lab.Text = editor.ToString();
					lab.Dock = DockStyle.Bottom;
					lab.Height = 18;
					lab.TextAlign = ContentAlignment.MiddleCenter;
					int pick = editor;
					EventHandler click = (s, ev) =>
					{
						chosen = pick;
						dlg.DialogResult = DialogResult.OK;
						dlg.Close();
					};
					pic.Click += click;
					lab.Click += click;
					card.Click += click;
					card.Controls.Add(pic);
					card.Controls.Add(lab);
					flow.Controls.Add(card);
				}
				dlg.Controls.Add(flow);
				dlg.FormClosed += (s, ev) =>
				{
					foreach (Control card in flow.Controls)
						foreach (Control child in card.Controls)
						{
							PictureBox pic = child as PictureBox;
							if (pic != null && pic.Image != null)
								pic.Image.Dispose();
						}
				};
				if (dlg.ShowDialog(this) != DialogResult.OK)
					return -1;
			}
			return chosen;
		}

		bool ChunkHasArt(byte[] chunks, int fileIndex)
		{
			int at = fileIndex * 512;
			if (at + 512 > chunks.Length)
				return false;
			for (int i = 0; i < 512; i += 2)
				if (((chunks[at + i] << 8) | chunks[at + i + 1]) != 0)
					return true;
			return false;
		}

		Bitmap ChunkThumb(byte[] tiles, byte[] blocks, byte[] chunks, int fileIndex)
		{
			Bitmap bmp = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			int sky = titleArgb != null && titleArgb.Length > 32 ? titleArgb[32] : unchecked((int)0xFF000080);
			int cbase = fileIndex * 512;
			for (int ty = 0; ty < 64; ty++)
				for (int tx = 0; tx < 64; tx++)
				{
					int x = tx * 4;
					int y = ty * 4;
					int bx = x / 16;
					int by = y / 16;
					int raw = (chunks[cbase + (by * 16 + bx) * 2] << 8) | chunks[cbase + (by * 16 + bx) * 2 + 1];
					int color = sky;
					int block = raw & 0x3FF;
					if ((block + 1) * 8 <= blocks.Length)
					{
						bool xflip = (raw & 0x800) != 0;
						bool yflip = (raw & 0x1000) != 0;
						int sx = (x / 8) & 1;
						int sy = (y / 8) & 1;
						if (xflip) sx ^= 1;
						if (yflip) sy ^= 1;
						int tw = block * 8 + (sx + sy * 2) * 2;
						int tileWord = (blocks[tw] << 8) | blocks[tw + 1];
						int tile = tileWord & 0x7FF;
						int pal = (tileWord >> 13) & 3;
						bool txf = ((tileWord & 0x800) != 0) ^ xflip;
						bool tyf = ((tileWord & 0x1000) != 0) ^ yflip;
						int px = x & 7;
						int py = y & 7;
						int ix = txf ? 7 - px : px;
						int iy = tyf ? 7 - py : py;
						if (tile >= 0 && (tile + 1) * 32 <= tiles.Length)
						{
							byte b = tiles[tile * 32 + iy * 4 + (ix >> 1)];
							int nib = (ix & 1) == 0 ? b >> 4 : b & 15;
							if (nib != 0 && titleArgb != null)
							{
								int idx = pal * 16 + nib;
								if (idx < titleArgb.Length)
									color = titleArgb[idx];
							}
						}
					}
					bmp.SetPixel(tx, ty, Color.FromArgb(color));
				}
			return bmp;
		}

		void SelectPiece()
		{
			if (pieceLock || layers.SelectedItem == null || pieceList.SelectedIndex < 0)
				return;
			string name = layers.SelectedItem.ToString();
			List<TitlePiece> list = PiecesOf(name);
			if (pieceList.SelectedIndex >= list.Count)
				return;
			TitlePiece piece = list[pieceList.SelectedIndex];
			placeLock = true;
			posX.Value = Math.Max(posX.Minimum, Math.Min(posX.Maximum, piece.X));
			posY.Value = Math.Max(posY.Minimum, Math.Min(posY.Maximum, piece.Y));
			framePick.Value = Math.Max(framePick.Minimum, Math.Min(framePick.Maximum, piece.Chunk));
			placeLock = false;
		}

		void PlaceChanged()
		{
			if (placeLock || layers.SelectedItem == null)
				return;
			string name = layers.SelectedItem.ToString();
			int extra = (int)framePick.Value;
			if (name == "Fundo" || name == "Emblema")
				extra = -1;
			if (name.StartsWith("Desenho ") && pieceList != null && pieceList.SelectedIndex >= 0)
			{
				List<TitlePiece> list = PiecesOf(name);
				if (pieceList.SelectedIndex < list.Count)
				{
					list[pieceList.SelectedIndex].X = (int)posX.Value;
					list[pieceList.SelectedIndex].Y = (int)posY.Value;
					list[pieceList.SelectedIndex].Chunk = (int)framePick.Value;
					pieceLock = true;
					pieceList.Items[pieceList.SelectedIndex] = "Chunk " + list[pieceList.SelectedIndex].Chunk + "  X " + list[pieceList.SelectedIndex].X + "  Y " + list[pieceList.SelectedIndex].Y;
					pieceLock = false;
				}
			}
			layerPlace[name] = new[] { (int)posX.Value, (int)posY.Value, extra };
			titleShotDirty = true;
			SaveLayerOrder();
			if (titleView != null)
				titleView.Invalidate();
		}

		void AddDrawLayer()
		{
			int n = 1;
			while (layers.Items.Contains("Desenho " + n))
				n++;
			string name = "Desenho " + n;
			layerPlace[name] = new[] { 16, 16, -1 };
			layers.Items.Add(name);
			layers.SelectedIndex = layers.Items.Count - 1;
			titleShotDirty = true;
			SaveLayerOrder();
			status.Text = name + " criada. Ver chunks mostra as artes. Clique uma para colocar e use X e Y para posicionar.";
		}

		int AppendTitleChunk()
		{
			string dir = Path.Combine(root, "asm-129", "lote15", "titulo");
			string chunks = Path.Combine(dir, "chunks.unc");
			string layout = Path.Combine(dir, "fg.bin");
			if (!File.Exists(chunks) || !File.Exists(layout))
				return 1;
			byte[] data = File.ReadAllBytes(chunks);
			int fileIndex = data.Length / 512;
			Array.Resize(ref data, (fileIndex + 1) * 512);
			File.WriteAllBytes(chunks, data);
			byte[] fg = File.ReadAllBytes(layout);
			if (fg.Length >= 2)
			{
				int w = fg[0] + 1;
				int h = fg[1] + 1;
				int need = 2 + w * h;
				if (fg.Length < need)
					Array.Resize(ref fg, need);
				int editor = fileIndex + 1;
				bool placed = false;
				for (int i = 2; i < need; i++)
					if (fg[i] == 0)
					{
						fg[i] = (byte)editor;
						placed = true;
						break;
					}
				if (!placed && need < 2 + 32 * 8)
				{
					fg[1] = (byte)(h);
					Array.Resize(ref fg, 2 + w * (h + 1));
					fg[2 + w * h] = (byte)editor;
				}
				File.WriteAllBytes(layout, fg);
			}
			return fileIndex + 1;
		}

		void TitleLayerChanged(object sender, EventArgs e)
		{
			if (titleTile == null)
				return;
			if (FundoSelected())
			{
				int chunk = 0;
				if (titleBg != null && titleBg.Length >= 34)
					chunk = titleBg[Math.Min(33, 2 + titleX)];
				SetTitleTile(chunk, 255);
			}
			else
			{
				int tile = 0;
				if (titleMap != null)
					tile = titleMap[titleY * TitleW + titleX] & 0x7FF;
				SetTitleTile(tile, 2047);
			}
			ShowPlace();
			if (titleView != null)
				titleView.Invalidate();
		}

		bool titleTileLock;

		void SetTitleTile(int value, int max)
		{
			if (titleTile == null)
				return;
			if (value < 0)
				value = 0;
			if (value > max)
				value = max;
			titleTileLock = true;
			titleTile.Maximum = max;
			titleTile.Value = value;
			titleTileLock = false;
		}

		bool FundoSelected()
		{
			return layers.SelectedItem != null && layers.SelectedItem.ToString() == "Fundo";
		}

		void LoadTitle()
		{
			string bgPath = Path.Combine(telasDir, "titulo-fundo.bin");
			if (File.Exists(bgPath) && new System.IO.FileInfo(bgPath).Length == 34)
				titleBg = File.ReadAllBytes(bgPath);
			else if (rom.Length >= 0x8168A + 34)
			{
				titleBg = new byte[34];
				Array.Copy(rom, 0x8168A, titleBg, 0, 34);
			}
			else
				titleBg = new byte[34];
			string side = Path.Combine(telasDir, "titulo.eni");
			byte[] eni = File.Exists(side) ? File.ReadAllBytes(side) : null;
			if (eni == null && rom.Length >= TitleAt + TitleLen)
			{
				eni = new byte[TitleLen];
				Array.Copy(rom, TitleAt, eni, 0, TitleLen);
			}
			titleMap = new ushort[TitleW * TitleH];
			if (eni == null) return;
			string tmp = Path.GetTempFileName();
			try
			{
				File.WriteAllBytes(tmp, eni);
				byte[] raw = Compression.Decompress(tmp, CompressionType.Enigma);
				int n = Math.Min(titleMap.Length, raw.Length / 2);
				for (int i = 0; i < n; i++)
					titleMap[i] = (ushort)((raw[i * 2] << 8) | raw[i * 2 + 1]);
			}
			catch (Exception ex)
			{
				status.Text = "O emblema do título não abriu: " + ex.Message;
			}
			finally
			{
				try { File.Delete(tmp); } catch { }
			}
		}

		void TitleView_Paint(object sender, PaintEventArgs e)
		{
			if (titleShotDirty || titleShot == null)
				RebuildTitleShot();
			if (titleShot == null)
				return;
			e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
			e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
			e.Graphics.DrawImage(titleShot, 0, 0, ViewW * 2, ViewH * 2);
			titleView.AutoScrollMinSize = new Size(ViewW * 2, ViewH * 2);
		}

		void RebuildTitleShot()
		{
			titleShotDirty = false;
			EnsureTitleArt();
			if (titleShot != null)
				titleShot.Dispose();
			titleShot = new Bitmap(ViewW, ViewH, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			int[] pix = new int[ViewW * ViewH];
			int sky = titleArgb != null && titleArgb.Length > 32 ? titleArgb[32] : unchecked((int)0xFF000080);
			for (int i = 0; i < pix.Length; i++)
				pix[i] = sky;
			if (titleArtError == null)
			{
				for (int i = 0; i < layers.Items.Count; i++)
				{
					string name = layers.Items[i].ToString();
					int[] place = PlaceOf(name);
					if (name == "Fundo") DrawFundo(pix, place[0], place[1]);
					else if (name == "Emblema") DrawEmblem(pix, place[0], place[1]);
					else if (name == "Sonic") DrawSprite(pix, sonicMaps, place[2] < 0 ? 7 : place[2], sonicArt, place[0], place[1], 1);
					else if (name == "Press Start") DrawSprite(pix, psbMaps, place[2] < 0 ? 1 : place[2], fgArt, place[0], place[1], 0);
					else if (name == "TM") DrawSprite(pix, psbMaps, place[2] < 0 ? 3 : place[2], tmArt, place[0], place[1], 1);
					else
					{
						List<TitlePiece> list = PiecesOf(name);
						if (list.Count == 0 && place[2] > 0)
							DrawChunkLayer(pix, place[2], place[0], place[1]);
						foreach (TitlePiece piece in list)
							DrawChunkLayer(pix, piece.Chunk, piece.X, piece.Y);
					}
				}
			}
			var data = titleShot.LockBits(new Rectangle(0, 0, ViewW, ViewH), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			if (data.Stride == ViewW * 4)
				System.Runtime.InteropServices.Marshal.Copy(pix, 0, data.Scan0, pix.Length);
			else
			{
				for (int y = 0; y < ViewH; y++)
					System.Runtime.InteropServices.Marshal.Copy(pix, y * ViewW, data.Scan0 + y * data.Stride, ViewW);
			}
			titleShot.UnlockBits(data);
		}

		void EnsureTitleArt()
		{
			if (titleArtReady)
				return;
			titleArtReady = true;
			try
			{
				string palPath = Path.Combine(root, "asm-129", "palette", "Title Screen.bin");
				byte[] pal = File.ReadAllBytes(palPath);
				titleArgb = new int[64];
				int colors = Math.Min(64, pal.Length / 2);
				byte[] ramp = { 0, 0x24, 0x49, 0x6D, 0x92, 0xB6, 0xDB, 0xFF };
				for (int i = 0; i < colors; i++)
				{
					int w = (pal[i * 2] << 8) | pal[i * 2 + 1];
					int r = ramp[(w >> 1) & 7];
					int g = ramp[(w >> 5) & 7];
					int b = ramp[(w >> 9) & 7];
					titleArgb[i] = unchecked((int)(0xFF000000 | (r << 16) | (g << 8) | b));
				}
				byte[] ghz1 = Compression.Decompress(Path.Combine(root, "asm-129", "artnem", "8x8 - GHZ1.nem"), CompressionType.Nemesis);
				byte[] ghz2 = Compression.Decompress(Path.Combine(root, "asm-129", "artnem", "8x8 - GHZ2.nem"), CompressionType.Nemesis);
				ghzArt = new byte[ghz1.Length + ghz2.Length];
				Array.Copy(ghz1, 0, ghzArt, 0, ghz1.Length);
				Array.Copy(ghz2, 0, ghzArt, ghz1.Length, ghz2.Length);
				fgArt = Compression.Decompress(Path.Combine(root, "asm-129", "artnem", "Title Screen Foreground.nem"), CompressionType.Nemesis);
				sonicArt = Compression.Decompress(Path.Combine(root, "asm-129", "artnem", "Title Screen Sonic.nem"), CompressionType.Nemesis);
				tmArt = Compression.Decompress(Path.Combine(root, "asm-129", "artnem", "Title Screen TM.nem"), CompressionType.Nemesis);
				blockArt = Compression.Decompress(Path.Combine(root, "asm-129", "map16", "GHZ.eni"), CompressionType.Enigma);
				chunkArt = Compression.Decompress(Path.Combine(root, "asm-129", "map256", "GHZ.kos"), CompressionType.Kosinski);
				if (rom.Length > 0xAF1C + 16)
				{
					byte[] son = new byte[Math.Min(0x900, rom.Length - 0xAF1C)];
					Array.Copy(rom, 0xAF1C, son, 0, son.Length);
					sonicMaps = MappingsFrame.Load(son, EngineVersion.S1);
					byte[] psb = new byte[Math.Min(0x200, rom.Length - 0xAE58)];
					Array.Copy(rom, 0xAE58, psb, 0, psb.Length);
					psbMaps = MappingsFrame.Load(psb, EngineVersion.S1);
				}
			}
			catch (Exception ex)
			{
				titleArtError = ex.Message;
				status.Text = "A prévia do título não abriu: " + ex.Message;
			}
		}

		void DrawFundo(int[] pix, int ox, int oy)
		{
			if (ghzArt == null || blockArt == null || chunkArt == null || titleBg == null)
				return;
			int lw = titleBg.Length >= 2 ? titleBg[0] + 1 : 1;
			int lh = titleBg.Length >= 2 ? titleBg[1] + 1 : 1;
			for (int ty = 0; ty < ViewH / 8; ty++)
				for (int tx = 0; tx < ViewW / 8; tx++)
				{
					int cx = tx / 32;
					int cy = ty / 32;
					if (cx >= lw || cy >= lh)
						continue;
					int at = 2 + cy * lw + cx;
					if (at >= titleBg.Length)
						continue;
					int chunk = titleBg[at] & 0x7F;
					int cbase = chunk * 512;
					if (cbase + 512 > chunkArt.Length)
						continue;
					int bx = (tx & 31) / 2;
					int by = (ty & 31) / 2;
					int word = cbase + (by * 16 + bx) * 2;
					int raw = (chunkArt[word] << 8) | chunkArt[word + 1];
					bool xflip = (raw & 0x800) != 0;
					bool yflip = (raw & 0x1000) != 0;
					int block = raw & 0x3FF;
					int bbase = block * 8;
					if (bbase + 8 > blockArt.Length)
						continue;
					int sx = tx & 1;
					int sy = ty & 1;
					if (xflip) sx ^= 1;
					if (yflip) sy ^= 1;
					int tw = bbase + (sx + sy * 2) * 2;
					int tileWord = (blockArt[tw] << 8) | blockArt[tw + 1];
					int tile = tileWord & 0x7FF;
					int pal = (tileWord >> 13) & 3;
					bool txf = ((tileWord & 0x800) != 0) ^ xflip;
					bool tyf = ((tileWord & 0x1000) != 0) ^ yflip;
					BlitTile(pix, tx * 8 + ox, ty * 8 + oy, ghzArt, tile, pal, txf, tyf);
				}
		}

		void DrawEmblem(int[] pix, int ox, int oy)
		{
			if (titleMap == null)
				return;
			for (int y = 0; y < TitleH; y++)
				for (int x = 0; x < TitleW; x++)
				{
					int word = titleMap[y * TitleW + x];
					int tile = word & 0x7FF;
					int pal = (word >> 13) & 3;
					bool xf = (word & 0x800) != 0;
					bool yf = (word & 0x1000) != 0;
					byte[] art = fgArt;
					int index = tile;
					if (tile >= 0x200 && fgArt != null && (tile - 0x200) * 32 < fgArt.Length)
						index = tile - 0x200;
					else
					{
						art = ghzArt;
						index = tile;
					}
					BlitTile(pix, ox + x * 8, oy + y * 8, art, index, pal, xf, yf);
				}
		}

		void DrawChunkLayer(int[] pix, int editorChunk, int ox, int oy)
		{
			if (editorChunk <= 0)
				return;
			string dir = Path.Combine(root, "asm-129", "lote15", "titulo");
			string tilePath = Path.Combine(dir, "tiles.unc");
			string blockPath = Path.Combine(dir, "blocks.unc");
			string chunkPath = Path.Combine(dir, "chunks.unc");
			if (!File.Exists(tilePath) || !File.Exists(blockPath) || !File.Exists(chunkPath))
				return;
			byte[] tiles = File.ReadAllBytes(tilePath);
			byte[] blocks = File.ReadAllBytes(blockPath);
			byte[] chunks = File.ReadAllBytes(chunkPath);
			int fileIndex = editorChunk - 1;
			if (fileIndex < 0 || (fileIndex + 1) * 512 > chunks.Length)
				return;
			int cbase = fileIndex * 512;
			for (int by = 0; by < 16; by++)
				for (int bx = 0; bx < 16; bx++)
				{
					int raw = (chunks[cbase + (by * 16 + bx) * 2] << 8) | chunks[cbase + (by * 16 + bx) * 2 + 1];
					int block = raw & 0x3FF;
					if ((block + 1) * 8 > blocks.Length)
						continue;
					bool xflip = (raw & 0x800) != 0;
					bool yflip = (raw & 0x1000) != 0;
					for (int sy = 0; sy < 2; sy++)
						for (int sx = 0; sx < 2; sx++)
						{
							int fx = xflip ? 1 - sx : sx;
							int fy = yflip ? 1 - sy : sy;
							int tw = block * 8 + (fx + fy * 2) * 2;
							int tileWord = (blocks[tw] << 8) | blocks[tw + 1];
							int tile = tileWord & 0x7FF;
							int pal = (tileWord >> 13) & 3;
							bool txf = ((tileWord & 0x800) != 0) ^ xflip;
							bool tyf = ((tileWord & 0x1000) != 0) ^ yflip;
							BlitTile(pix, ox + (bx * 2 + sx) * 8, oy + (by * 2 + sy) * 8, tiles, tile, pal, txf, tyf);
						}
				}
		}

		void DrawSprite(int[] pix, List<MappingsFrame> maps, int frame, byte[] art, int ox, int oy, int palForce)
		{
			if (maps == null || art == null || frame < 0 || frame >= maps.Count)
				return;
			MappingsFrame map = maps[frame];
			for (int i = 0; i < map.TileCount; i++)
			{
				MappingsTile piece = map[i];
				int pal = piece.Tile.Palette;
				if (pal == 0)
					pal = palForce;
				for (int ty = 0; ty < piece.Height; ty++)
					for (int tx = 0; tx < piece.Width; tx++)
					{
						int sx = piece.Tile.XFlip ? piece.Width - 1 - tx : tx;
						int sy = piece.Tile.YFlip ? piece.Height - 1 - ty : ty;
						BlitTile(pix, ox + piece.X + tx * 8, oy + piece.Y + ty * 8, art, piece.Tile.Tile + sx * piece.Height + sy, pal, piece.Tile.XFlip, piece.Tile.YFlip);
					}
			}
		}

		void BlitTile(int[] pix, int dstX, int dstY, byte[] art, int tile, int pal, bool xflip, bool yflip)
		{
			if (art == null || titleArgb == null || tile < 0)
				return;
			int src = tile * 32;
			if (src + 32 > art.Length)
				return;
			for (int py = 0; py < 8; py++)
				for (int px = 0; px < 8; px++)
				{
					int sx = xflip ? 7 - px : px;
					int sy = yflip ? 7 - py : py;
					byte b = art[src + sy * 4 + (sx >> 1)];
					int nib = (sx & 1) == 0 ? b >> 4 : b & 0xF;
					if (nib == 0)
						continue;
					int dx = dstX + px;
					int dy = dstY + py;
					if ((uint)dx >= ViewW || (uint)dy >= ViewH)
						continue;
					int color = pal * 16 + nib;
					if (color < titleArgb.Length)
						pix[dy * ViewW + dx] = titleArgb[color];
				}
		}

		void TitleView_MouseDown(object sender, MouseEventArgs e)
		{
			int px = e.X / 2;
			int py = e.Y / 2;
			if (FundoSelected() && titleBg != null)
			{
				int cx = px / 256;
				if (cx < 0 || cx >= 32 || 2 + cx >= titleBg.Length) return;
				titleX = cx;
				SetTitleTile(titleBg[2 + cx], 255);
				titleView.Invalidate();
				return;
			}
			int x = px / 8 - 3;
			int y = py / 8 - 4;
			if (x < 0 || y < 0 || x >= TitleW || y >= TitleH || titleMap == null) return;
			titleX = x;
			titleY = y;
			SetTitleTile(titleMap[y * TitleW + x] & 0x7FF, 2047);
			titleView.Invalidate();
		}

		void SaveTitle()
		{
			Directory.CreateDirectory(telasDir);
			SaveLayerOrder();
			if (titleBg != null && titleBg.Length == 34)
				File.WriteAllBytes(Path.Combine(telasDir, "titulo-fundo.bin"), titleBg);
			status.Text = "Camadas gravadas. O emblema do jogo continua o original. Uma cópia de chunk não mexe no outro.";
		}

		void BuildSpecial()
		{
			ComboBox stages = new ComboBox();
			stages.DropDownStyle = ComboBoxStyle.DropDownList;
			stages.Items.AddRange(new object[] { "Stage 1", "Stage 2", "Stage 3", "Stage 4", "Stage 5", "Stage 6" });
			stages.Left = 8;
			stages.Top = 4;
			stages.Width = 120;
			ssBlock = new NumericUpDown();
			ssBlock.Left = 140;
			ssBlock.Top = 4;
			ssBlock.Width = 70;
			ssBlock.Maximum = 255;
			ssBlock.ValueChanged += (s, e) =>
			{
				if (ssGrid == null) return;
				int i = ssY * 64 + ssX;
				if (i >= 0 && i < ssGrid.Length)
					ssGrid[i] = (byte)ssBlock.Value;
				if (ssView != null) ssView.Invalidate();
			};
			Button save = new Button();
			save.Text = "Gravar stage";
			save.Left = 230;
			save.Top = 2;
			save.Width = 120;
			save.Click += (s, e) => SaveSpecial();
			Panel top = new Panel();
			top.Dock = DockStyle.Top;
			top.Height = 32;
			top.Controls.Add(stages);
			top.Controls.Add(ssBlock);
			top.Controls.Add(save);
			ssView = new Panel();
			ssView.Dock = DockStyle.Fill;
			ssView.AutoScroll = true;
			ssView.Paint += (s, e) =>
			{
				if (ssGrid == null) return;
				int rows = Math.Max(1, ssGrid.Length / 64);
				for (int y = 0; y < rows; y++)
					for (int x = 0; x < 64 && y * 64 + x < ssGrid.Length; x++)
					{
						int id = ssGrid[y * 64 + x];
						if (id == 0) continue;
						using (Brush b = new SolidBrush(Color.FromArgb(30 + (id * 37) % 200, 40 + (id * 17) % 180, 50 + (id * 53) % 180)))
							e.Graphics.FillRectangle(b, x * 6, y * 6, 5, 5);
					}
				e.Graphics.DrawRectangle(Pens.Red, ssX * 6, ssY * 6, 5, 5);
			};
			ssView.MouseDown += (s, e) =>
			{
				if (ssGrid == null) return;
				int x = e.X / 6;
				int y = e.Y / 6;
				int rows = Math.Max(1, ssGrid.Length / 64);
				if (x < 0 || y < 0 || x >= 64 || y >= rows || y * 64 + x >= ssGrid.Length) return;
				ssX = x;
				ssY = y;
				ssBlock.Value = ssGrid[y * 64 + x];
				ssView.Invalidate();
			};
			stages.SelectedIndexChanged += (s, e) => LoadSpecial(stages.SelectedIndex);
			host.Controls.Add(ssView);
			host.Controls.Add(top);
			stages.SelectedIndex = 0;
			status.Text = "Cada célula é um bloco do special stage. 0 é vazio. Grave e abra o JOGAR.bat. Se o desenho ficar maior que o espaço da ROM, ele não entra.";
		}

		void LoadSpecial(int stage)
		{
			ssStage = stage;
			ssGrid = null;
			if (stage < 0 || stage >= SsFile.Length) return;
			string side = Path.Combine(telasDir, "ss" + (stage + 1) + ".eni");
			string disk = Path.Combine(root, "asm-129", "sslayout", SsFile[stage]);
			string path = File.Exists(side) ? side : disk;
			try
			{
				if (!File.Exists(path))
				{
					status.Text = "Não achei " + path;
					return;
				}
				byte[] raw = Compression.Decompress(path, CompressionType.Enigma);
				if (raw.Length < 64)
				{
					status.Text = "O stage abriu com " + raw.Length + " bytes.";
					return;
				}
				int rows = raw.Length / 64;
				ssGrid = new byte[rows * 64];
				Array.Copy(raw, ssGrid, ssGrid.Length);
				ssX = 0;
				ssY = 0;
				if (ssBlock != null)
					ssBlock.Value = ssGrid[0];
				if (ssView != null)
				{
					ssView.AutoScrollMinSize = new Size(64 * 6 + 8, rows * 6 + 8);
					ssView.Invalidate();
				}
				status.Text = "Stage " + (stage + 1) + ": " + rows + " linhas de 64 blocos.";
			}
			catch (Exception ex)
			{
				status.Text = "O special stage não abriu: " + ex.Message;
			}
		}

		void SaveSpecial()
		{
			if (ssGrid == null || ssStage < 0 || ssStage >= SsSize.Length) return;
			try
			{
				string tmp = Path.Combine(Path.GetTempPath(), "ss-novo.eni");
				Compression.Compress(ssGrid, tmp, CompressionType.Enigma);
				byte[] eni = File.ReadAllBytes(tmp);
				if (eni.Length > SsSize[ssStage])
				{
					status.Text = "O stage ficou com " + eni.Length + " bytes. O espaço na ROM é " + SsSize[ssStage] + ". Não gravei.";
					return;
				}
				Directory.CreateDirectory(telasDir);
				File.WriteAllBytes(Path.Combine(telasDir, "ss" + (ssStage + 1) + ".eni"), eni);
				string disk = Path.Combine(root, "asm-129", "sslayout", SsFile[ssStage]);
				File.WriteAllBytes(disk, eni);
				status.Text = "Stage " + (ssStage + 1) + " gravado (" + eni.Length + " bytes). Abra o JOGAR.bat.";
			}
			catch (Exception ex)
			{
				status.Text = "Não consegui gravar o stage: " + ex.Message;
			}
		}

		void BuildCredits()
		{
			credPieces = new List<List<int>>();
			credBlob = null;
			string side = Path.Combine(telasDir, "creditos.bin");
			if (File.Exists(side))
			{
				byte[] file = File.ReadAllBytes(side);
				if (file.Length > 8 && file[0] == (byte)'C')
				{
					int len = (file[4] << 24) | (file[5] << 16) | (file[6] << 8) | file[7];
					if (8 + len <= file.Length)
					{
						credBlob = new byte[len];
						Array.Copy(file, 8, credBlob, 0, len);
					}
				}
			}
			if (credBlob == null && rom.Length > CredAt + 32)
			{
				credEnd = CredEnd(rom, CredAt);
				credBlob = new byte[credEnd - CredAt];
				Array.Copy(rom, CredAt, credBlob, 0, credBlob.Length);
			}
			Panel scroll = new Panel();
			scroll.Dock = DockStyle.Fill;
			scroll.AutoScroll = true;
			if (credBlob == null)
			{
				status.Text = "Não achei os créditos na ROM.";
				host.Controls.Add(scroll);
				return;
			}
			int frames = Math.Min(CredNames.Length, credBlob.Length / 2);
			credText = new TextBox[frames];
			for (int f = 0; f < frames; f++)
			{
				int at = (credBlob[f * 2] << 8) | credBlob[f * 2 + 1];
				List<int> pieces = Pieces(credBlob, at);
				credPieces.Add(pieces);
				Label n = new Label();
				n.Text = CredNames[f];
				n.Left = 8;
				n.Top = 8 + f * 28;
				n.Width = 160;
				credText[f] = new TextBox();
				credText[f].Left = 176;
				credText[f].Top = 6 + f * 28;
				credText[f].Width = 420;
				credText[f].CharacterCasing = CharacterCasing.Upper;
				credText[f].Text = PageText(pieces);
				scroll.Controls.Add(n);
				scroll.Controls.Add(credText[f]);
			}
			Button save = new Button();
			save.Text = "Gravar créditos";
			save.Left = 610;
			save.Top = 8;
			save.Width = 140;
			save.Click += (s, e) => SaveCredits();
			scroll.Controls.Add(save);
			host.Controls.Add(scroll);
			status.Text = "Cada letra precisa existir na fonte dos créditos (A–H, L, M, N, O, P, R, S, T, U, Y, F, G, I, 2). O tamanho da letra não muda.";
		}

		static int CredEnd(byte[] data, int map)
		{
			int end = map + 22;
			int frames = 11;
			for (int f = 0; f < frames; f++)
			{
				int at = map + ((data[map + f * 2] << 8) | data[map + f * 2 + 1]);
				if (at < 0 || at >= data.Length) continue;
				int count = data[at];
				int span = at + 1 + count * 5;
				if (span > end && span <= data.Length) end = span;
			}
			return end;
		}

		static List<int> Pieces(byte[] blob, int at)
		{
			List<int> list = new List<int>();
			if (at < 0 || at >= blob.Length) return list;
			int count = blob[at];
			for (int i = 0; i < count; i++)
			{
				int p = at + 1 + i * 5;
				if (p + 5 > blob.Length) break;
				list.Add(p);
			}
			list.Sort((a, b) =>
			{
				int ya = (sbyte)blob[a];
				int yb = (sbyte)blob[b];
				if (ya != yb) return ya.CompareTo(yb);
				return ((sbyte)blob[a + 4]).CompareTo((sbyte)blob[b + 4]);
			});
			return list;
		}

		string PageText(List<int> pieces)
		{
			StringBuilder sb = new StringBuilder();
			foreach (int p in pieces)
			{
				byte tile = credBlob[p + 3];
				char ch;
				sb.Append(Letter.TryGetValue(tile, out ch) ? ch : '?');
			}
			return sb.ToString();
		}

		void SaveCredits()
		{
			if (credBlob == null || credText == null) return;
			for (int f = 0; f < credText.Length; f++)
			{
				string text = (credText[f].Text ?? "").ToUpperInvariant().Replace(" ", "");
				List<int> pieces = credPieces[f];
				if (text.Length != pieces.Count)
				{
					status.Text = CredNames[f] + " tem " + pieces.Count + " letras. O texto ficou com " + text.Length + ". Não gravei.";
					return;
				}
				for (int i = 0; i < pieces.Count; i++)
				{
					byte tile;
					if (!TileOf.TryGetValue(text[i], out tile))
					{
						status.Text = "A letra " + text[i] + " não existe na fonte dos créditos.";
						return;
					}
					credBlob[pieces[i] + 3] = tile;
				}
			}
			byte[] file = new byte[8 + credBlob.Length];
			file[0] = (byte)'C'; file[1] = (byte)'R'; file[2] = (byte)'D'; file[3] = (byte)'1';
			file[4] = (byte)(credBlob.Length >> 24);
			file[5] = (byte)(credBlob.Length >> 16);
			file[6] = (byte)(credBlob.Length >> 8);
			file[7] = (byte)credBlob.Length;
			Array.Copy(credBlob, 0, file, 8, credBlob.Length);
			Directory.CreateDirectory(telasDir);
			File.WriteAllBytes(Path.Combine(telasDir, "creditos.bin"), file);
			status.Text = "Créditos gravados. Abra o JOGAR.bat.";
		}
	}
}

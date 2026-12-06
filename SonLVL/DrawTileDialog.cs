using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using SonicRetro.SonLVL.API;

namespace SonicRetro.SonLVL.GUI
{
	public partial class DrawTileDialog : Form
	{
		public DrawTileDialog()
		{
			InitializeComponent();
			KeyPreview = true;
			Smooth(panel3);
			TilePicture.MouseWheel += CanvasWheel;
			panel3.MouseWheel += CanvasWheel;
			TilePicture.MouseEnter += (s, ev) => TilePicture.Focus();
			panel3.Resize += (s, ev) =>
			{
				if (chunkMode && tile != null && TilePicture.Width <= panel3.ClientSize.Width && TilePicture.Height <= panel3.ClientSize.Height)
					CenterCanvas();
			};
			selectToolStripButton = new ToolStripButton("Sel")
			{
				DisplayStyle = ToolStripItemDisplayStyle.Text,
				ToolTipText = "Selecionar. Arraste um retângulo para recortar, copiar, colar e mover."
			};
			selectToolStripButton.Click += selectToolStripButton_Click;
			ToolStripButton cutButton = new ToolStripButton("Cut")
			{
				DisplayStyle = ToolStripItemDisplayStyle.Text,
				ToolTipText = "Recortar (Ctrl+X)"
			};
			cutButton.Click += (s, ev) => CutSelection();
			ToolStripButton pasteButton = new ToolStripButton("Paste")
			{
				DisplayStyle = ToolStripItemDisplayStyle.Text,
				ToolTipText = "Colar (Ctrl+V). Uma imagem maior que o tile vira um chunk e cria os tiles."
			};
			pasteButton.Click += (s, ev) => PasteSelection();
			toolStrip1.Items.Add(selectToolStripButton);
			toolStrip1.Items.Add(cutButton);
			toolStrip1.Items.Add(pasteButton);
			BuildChunkTools();
			FormClosed += (s, ev) => DisposeChunkResources();
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if (keyData == (Keys.Control | Keys.C))
			{
				CopySelection();
				return true;
			}
			if (keyData == (Keys.Control | Keys.X))
			{
				CutSelection();
				return true;
			}
			if (keyData == (Keys.Control | Keys.V))
			{
				PasteSelection();
				return true;
			}
			if (keyData == Keys.Delete && chunkMode && tool == Tool.Scale && activeLayer >= 0 && !numericUpDown1.Focused)
			{
				RemoveActiveLayer();
				return true;
			}
			return base.ProcessCmdKey(ref msg, keyData);
		}

		private void okButton_Click(object sender, EventArgs e)
		{
			if (chunkMode)
				FlattenIntoTile();
			Close();
		}

		private void cancelButton_Click(object sender, EventArgs e)
		{
			Close();
		}

		private Point selectedColor;
		private void PalettePanel_Paint(object sender, PaintEventArgs e)
		{
			e.Graphics.Clear(Color.Black);
			for (int y = 0; y <= 3; y++)
				for (int x = 0; x <= 15; x++)
				{
					e.Graphics.FillRectangle(new SolidBrush(LevelData.PaletteToColor(y, x, false)), x * 16, y * 16, 16, 16);
					e.Graphics.DrawRectangle(Pens.White, x * 16, y * 16, 15, 15);
				}
			e.Graphics.DrawRectangle(new Pen(Color.Yellow, 2), selectedColor.X * 16, selectedColor.Y * 16, 16, 16);
		}

		private void PalettePanel_MouseDown(object sender, MouseEventArgs e)
		{
			selectedColor = new Point(e.X / 16, e.Y / 16);
			PalettePanel.Invalidate();
		}

		public BitmapBits tile;
		private void TilePicture_Paint(object sender, PaintEventArgs e)
		{
			if (tile == null)
				return;
			e.Graphics.SetOptions();
			if (chunkMode)
				DrawChunk(e.Graphics);
			else
				DrawTileSurface(e.Graphics);
			if (tool == Tool.Eraser && eraserHoverOn)
				DrawEraserOutline(e.Graphics);
		}

		private Tool tool;
		private void TilePicture_MouseDown(object sender, MouseEventArgs e)
		{
			if (e.Button != MouseButtons.Left || tile == null)
				return;
			if (chunkMode && ChunkMouseDown(e))
				return;
			Point cell = CellAt(e.Location);
			switch (tool)
			{
				case Tool.Pencil:
					tile[cell.X, cell.Y] = SelectedIndex();
					lastpoint = cell;
					DrawTile();
					break;
				case Tool.Fill:
					tile.FloodFill(SelectedIndex(), cell.X, cell.Y);
					DrawTile();
					break;
				case Tool.Select:
					selecting = true;
					selAnchor = cell;
					selection = new Rectangle(cell.X, cell.Y, 1, 1);
					DrawTile();
					break;
			}
		}

		Point lastpoint;
		private void TilePicture_MouseMove(object sender, MouseEventArgs e)
		{
			if (tile != null && tool == Tool.Eraser)
			{
				Point hover = CellAt(e.Location, false);
				if (!eraserHoverOn || hover != eraserHover)
				{
					eraserHoverOn = true;
					eraserHover = hover;
					TilePicture.Invalidate();
				}
			}
			if (e.Button != MouseButtons.Left || tile == null)
				return;
			if (chunkMode && ChunkMouseMove(e))
				return;
			if (tool == Tool.Pencil)
			{
				if (new Rectangle(Point.Empty, TilePicture.Size).Contains(e.Location))
				{
					Point cell = CellAt(e.Location);
					tile.DrawLine(SelectedIndex(), lastpoint, cell);
					tile[cell.X, cell.Y] = SelectedIndex();
					lastpoint = cell;
				}
				DrawTile();
			}
			else if (tool == Tool.Select && selecting)
			{
				Point cell = CellAt(e.Location);
				int x1 = Math.Min(selAnchor.X, cell.X);
				int y1 = Math.Min(selAnchor.Y, cell.Y);
				int x2 = Math.Max(selAnchor.X, cell.X);
				int y2 = Math.Max(selAnchor.Y, cell.Y);
				selection = new Rectangle(x1, y1, x2 - x1 + 1, y2 - y1 + 1);
				DrawMove();
			}
		}

		void DrawMove()
		{
			if (chunkMode)
				TilePicture.Invalidate();
			else
				DrawTile();
		}

		static void Smooth(Control control)
		{
			PropertyInfo prop = typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);
			if (prop != null)
				prop.SetValue(control, true, null);
		}

		private void TilePicture_MouseUp(object sender, MouseEventArgs e)
		{
			bool moved = movingSelection && movedPixels != null;
			selecting = false;
			movingSelection = false;
			drag = DragKind.None;
			if (moved)
			{
				FinishContentMove();
				DrawTile();
			}
		}

		private void DrawTile()
		{
			if (tile == null)
				return;
			if (chunkMode)
				stillDirty = true;
			TilePicture.Invalidate();
		}

		void DrawTileSurface(Graphics g)
		{
			g.Clear(LevelData.PaletteToColor(2, 0, false));
			int zoom = Math.Max(1, (int)numericUpDown1.Value);
			using (Bitmap bmp = tile.Scale(zoom).ToBitmap(LevelData.BmpPal))
				Blit(g, bmp, new Rectangle(0, 0, tile.Width * zoom, tile.Height * zoom));
			if (target == DrawTarget.Block)
			{
				using (Pen pen = new Pen(Color.FromArgb(180, Color.Yellow)))
				{
					g.DrawLine(pen, 8 * zoom, 0, 8 * zoom, tile.Height * zoom);
					g.DrawLine(pen, 0, 8 * zoom, tile.Width * zoom, 8 * zoom);
				}
			}
			if (selection.Width > 0 && selection.Height > 0)
				g.DrawRectangle(Pens.Yellow, selection.X * zoom, selection.Y * zoom, Math.Max(1, selection.Width * zoom - 1), Math.Max(1, selection.Height * zoom - 1));
		}

		private void numericUpDown1_ValueChanged(object sender, EventArgs e)
		{
			if (tile == null)
				return;
			RememberScroll();
			int zoom = Math.Max(1, (int)numericUpDown1.Value);
			if (chunkMode)
				TilePicture.Size = new Size(tile.Width * 3 * zoom, tile.Height * 3 * zoom);
			else
				TilePicture.Size = new Size(tile.Width * zoom, tile.Height * zoom);
			DrawTile();
			if (wheelZoom)
				return;
			LayoutCanvasScroll(chunkMode);
		}

		int keptX, keptY;

		void RememberScroll()
		{
			keptX = Math.Abs(panel3.AutoScrollPosition.X);
			keptY = Math.Abs(panel3.AutoScrollPosition.Y);
		}

		HScrollBar hScroll;
		VScrollBar vScroll;

		void EnsureBars()
		{
			if (vScroll != null)
				return;
			panel3.AutoScroll = false;
			panel3.Dock = DockStyle.None;
			vScroll = new VScrollBar();
			vScroll.Width = SystemInformation.VerticalScrollBarWidth;
			hScroll = new HScrollBar();
			hScroll.Height = SystemInformation.HorizontalScrollBarHeight;
			vScroll.Scroll += (s, ev) => MoveCanvas();
			hScroll.Scroll += (s, ev) => MoveCanvas();
			panel5.Controls.Add(hScroll);
			panel5.Controls.Add(vScroll);
			hScroll.BringToFront();
			vScroll.BringToFront();
			panel5.Resize += (s, ev) => LayoutCanvasScroll(false);
			TilePicture.MouseLeave += (s, ev) =>
			{
				eraserHoverOn = false;
				TilePicture.Invalidate();
			};
		}

		void MoveCanvas()
		{
			if (hScroll == null || panel3.ClientSize.Width < 1)
				return;
			int x = hScroll.Enabled ? -hScroll.Value : Math.Max(0, (panel3.ClientSize.Width - TilePicture.Width) / 2);
			int y = vScroll.Enabled ? -vScroll.Value : Math.Max(0, (panel3.ClientSize.Height - TilePicture.Height) / 2);
			TilePicture.Location = new Point(x, y);
		}

		void SetBar(ScrollBar bar, int content, int view, int want)
		{
			int large = Math.Max(1, view);
			int maximum = Math.Max(large, content);
			bar.Minimum = 0;
			if (bar.Value != 0)
				bar.Value = 0;
			if (bar.Maximum < maximum)
				bar.Maximum = maximum;
			bar.LargeChange = Math.Min(large, Math.Max(1, bar.Maximum));
			bar.SmallChange = 16;
			bar.Maximum = maximum;
			int maxValue = Math.Max(0, bar.Maximum - bar.LargeChange + 1);
			if (want < 0)
				want = 0;
			if (want > maxValue)
				want = maxValue;
			bar.Value = want;
		}

		bool wheelZoom;

		void CenterCanvas()
		{
			LayoutCanvasScroll(true);
		}

		bool layingScroll;

		void LayoutCanvasScroll(bool center)
		{
			if (tile == null || layingScroll)
				return;
			layingScroll = true;
			EnsureBars();
			int zoom = Math.Max(1, (int)numericUpDown1.Value);
			int mul = chunkMode ? 3 : 1;
			int contentW = tile.Width * mul * zoom;
			int contentH = tile.Height * mul * zoom;
			TilePicture.Anchor = AnchorStyles.Top | AnchorStyles.Left;
			TilePicture.Size = new Size(contentW, contentH);
			panel5.PerformLayout();
			int barW = SystemInformation.VerticalScrollBarWidth;
			int barH = SystemInformation.HorizontalScrollBarHeight;
			int left = Math.Max(toolStrip1.Width, toolStrip1.Right);
			int right = panel5.ClientSize.Width;
			if (layerHost != null && layerHost.Visible)
				right -= Math.Max(layerHost.Width, 1);
			int top = 0;
			int bottom = panel5.ClientSize.Height;
			int viewW = Math.Max(1, right - left - barW);
			int viewH = Math.Max(1, bottom - top - barH);
			bool needV = contentH > viewH;
			bool needH = contentW > viewW;
			if (!needH)
				viewH = Math.Max(1, bottom - top);
			vScroll.Visible = chunkMode;
			vScroll.Enabled = needV;
			vScroll.SetBounds(right - barW, top, barW, Math.Max(1, bottom - top - (needH ? barH : 0)));
			hScroll.Visible = needH;
			hScroll.Enabled = needH;
			hScroll.SetBounds(left, bottom - barH, viewW, barH);
			panel3.SetBounds(left, top, viewW, vScroll.Height);
			int wantX = center ? tile.Width * zoom - viewW / 2 : hScroll.Value;
			int wantY = center ? tile.Height * zoom - panel3.Height / 2 : vScroll.Value;
			SetBar(hScroll, contentW, panel3.Width, wantX);
			SetBar(vScroll, contentH, panel3.Height, wantY);
			vScroll.BringToFront();
			hScroll.BringToFront();
			MoveCanvas();
			layingScroll = false;
		}

		void CanvasWheel(object sender, MouseEventArgs e)
		{
			HandledMouseEventArgs handled = e as HandledMouseEventArgs;
			if (handled != null)
				handled.Handled = true;
			if (!chunkMode || tile == null)
				return;
			int oldZoom = Math.Max(1, (int)numericUpDown1.Value);
			int next = oldZoom + (e.Delta > 0 ? 1 : -1);
			if (next < (int)numericUpDown1.Minimum || next > (int)numericUpDown1.Maximum)
				return;
			Control source = (Control)sender;
			Point picture = source == TilePicture ? e.Location : TilePicture.PointToClient(source.PointToScreen(e.Location));
			Point viewport = panel3.PointToClient(TilePicture.PointToScreen(picture));
			double worldX = picture.X / (double)oldZoom;
			double worldY = picture.Y / (double)oldZoom;
			wheelZoom = true;
			numericUpDown1.Value = next;
			wheelZoom = false;
			LayoutCanvasScroll(false);
			if (hScroll != null && vScroll != null)
			{
				SetBar(hScroll, TilePicture.Width, Math.Max(1, panel3.ClientSize.Width), (int)Math.Round(worldX * next) - viewport.X);
				SetBar(vScroll, TilePicture.Height, Math.Max(1, panel3.ClientSize.Height), (int)Math.Round(worldY * next) - viewport.Y);
				MoveCanvas();
			}
		}

		Cursor pencilcur, fillcur;
		private void DrawTileDialog_Shown(object sender, EventArgs e)
		{
			using (System.IO.MemoryStream ms = new System.IO.MemoryStream(Properties.Resources.pencilcur))
				pencilcur = new Cursor(ms);
			using (System.IO.MemoryStream ms = new System.IO.MemoryStream(Properties.Resources.fillcur))
				fillcur = new Cursor(ms);
			TilePicture.Cursor = pencilcur;
			TilePicture.MouseUp += TilePicture_MouseUp;
			TilePicture.Size = new Size(tile.Width * (int)numericUpDown1.Value, tile.Height * (int)numericUpDown1.Value);
			if (target == DrawTarget.Chunk)
				EnterChunkMode();
			else if (target == DrawTarget.Block)
				Text = "SonLVL - Draw Block 16×16";
			else
				Text = "SonLVL - Draw Tile " + tile.Width + "×" + tile.Height;
		}

		private void TilePicture_Resize(object sender, EventArgs e)
		{
			TilePicture.Invalidate();
		}

		private void pencilToolStripButton_Click(object sender, EventArgs e)
		{
			SetTool(Tool.Pencil);
		}

		private void fillToolStripButton_Click(object sender, EventArgs e)
		{
			SetTool(Tool.Fill);
		}

		private void selectToolStripButton_Click(object sender, EventArgs e)
		{
			SetTool(Tool.Select);
		}

		byte SelectedIndex()
		{
			return (byte)((selectedColor.Y * 16) + selectedColor.X);
		}

		Point CellAt(Point location)
		{
			return CellAt(location, true);
		}

		Point CellAt(Point location, bool clamp)
		{
			int zoom = Math.Max(1, (int)numericUpDown1.Value);
			Point origin = chunkMode ? new Point(-tile.Width, -tile.Height) : Point.Empty;
			int x = location.X / zoom + origin.X;
			int y = location.Y / zoom + origin.Y;
			if (!clamp)
				return new Point(x, y);
			if (x < 0) x = 0;
			if (y < 0) y = 0;
			if (x >= tile.Width) x = tile.Width - 1;
			if (y >= tile.Height) y = tile.Height - 1;
			return new Point(x, y);
		}

		void CopySelection()
		{
			if (chunkMode && WantLayerClipboard())
			{
				SetClipboardImage(layers[activeLayer].Image);
				return;
			}
			if (chunkMode && selection.Width > 0 && selection.Height > 0)
			{
				using (Bitmap copy = CopyVisibleSelection())
					SetClipboardImage(copy);
				return;
			}
			if (tile == null || selection.Width <= 0 || selection.Height <= 0)
				return;
			clipW = selection.Width;
			clipH = selection.Height;
			clip = new byte[clipW * clipH];
			using (Bitmap bmp = new Bitmap(clipW, clipH))
			{
				for (int y = 0; y < clipH; y++)
					for (int x = 0; x < clipW; x++)
					{
						byte ix = tile[selection.X + x, selection.Y + y];
						clip[y * clipW + x] = ix;
						bmp.SetPixel(x, y, LevelData.PaletteToColor(ix / 16, ix % 16, false));
					}
				try
				{
					Clipboard.SetImage(bmp);
				}
				catch (Exception)
				{
				}
			}
		}

		void CutSelection()
		{
			if (chunkMode && WantLayerClipboard())
			{
				SetClipboardImage(layers[activeLayer].Image);
				RemoveActiveLayer();
				return;
			}
			if (chunkMode && selection.Width > 0 && selection.Height > 0)
			{
				CopySelection();
				if (!selectionFloating)
					LiftSelection(true);
				if (selectionImage != null)
				{
					selectionImage.Dispose();
					selectionImage = null;
				}
				selectionFloating = false;
				selectionMask = null;
				selection = Rectangle.Empty;
				DrawTile();
				return;
			}
			if (tile == null || selection.Width <= 0 || selection.Height <= 0)
				return;
			CopySelection();
			for (int y = 0; y < selection.Height; y++)
				for (int x = 0; x < selection.Width; x++)
					tile[selection.X + x, selection.Y + y] = 0;
			DrawTile();
		}

		void PasteSelection()
		{
			if (tile == null)
				return;
			if (TryPasteClipboardImage())
				return;
			if (clip == null || clipW <= 0 || clipH <= 0)
				return;
			int x0 = selection.Width > 0 ? selection.X : 0;
			int y0 = selection.Height > 0 ? selection.Y : 0;
			for (int y = 0; y < clipH; y++)
				for (int x = 0; x < clipW; x++)
				{
					int dx = x0 + x;
					int dy = y0 + y;
					if (dx >= 0 && dy >= 0 && dx < tile.Width && dy < tile.Height)
						tile[dx, dy] = clip[y * clipW + x];
				}
			int w = Math.Min(clipW, tile.Width - x0);
			int h = Math.Min(clipH, tile.Height - y0);
			if (w > 0 && h > 0)
				selection = new Rectangle(x0, y0, w, h);
			DrawTile();
		}

		bool WantLayerClipboard()
		{
			if (!chunkMode || activeLayer < 0 || activeLayer >= layers.Count || layers[activeLayer].Image == null)
				return false;
			if (tool == Tool.Select && (selection.Width > 1 || selection.Height > 1))
				return false;
			return tool == Tool.Scale || selection.Width <= 1;
		}

		bool TryPasteClipboardImage()
		{
			Bitmap src = ReadClipboardBitmap();
			if (src == null)
				return false;
			if (chunkMode)
			{
				PlaceLayer(src);
				return true;
			}
			using (src)
			{
				bool bigger = src.Width > tile.Width || src.Height > tile.Height;
				Rectangle dest;
				if (bigger)
				{
					if (selection.Width > 1 || selection.Height > 1)
						dest = selection;
					else
						dest = new Rectangle(0, 0, tile.Width, tile.Height);
				}
				else
				{
					int x0 = selection.Width > 0 ? selection.X : 0;
					int y0 = selection.Height > 0 ? selection.Y : 0;
					dest = new Rectangle(x0, y0, src.Width, src.Height);
				}
				using (Bitmap scaled = new Bitmap(dest.Width, dest.Height))
				{
					using (Graphics g = Graphics.FromImage(scaled))
					{
						g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
						g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
						g.DrawImage(src, 0, 0, dest.Width, dest.Height);
					}
					for (int y = 0; y < dest.Height; y++)
						for (int x = 0; x < dest.Width; x++)
						{
							int dx = dest.X + x;
							int dy = dest.Y + y;
							if (dx >= 0 && dy >= 0 && dx < tile.Width && dy < tile.Height)
								tile[dx, dy] = NearestPalette(scaled.GetPixel(x, y));
						}
				}
				int left = Math.Max(0, dest.X);
				int top = Math.Max(0, dest.Y);
				int w = Math.Min(dest.Width, tile.Width - left);
				int h = Math.Min(dest.Height, tile.Height - top);
				if (w > 0 && h > 0)
					selection = new Rectangle(left, top, w, h);
				DrawTile();
			}
			return true;
		}

		public enum DrawTarget { Tile, Block, Chunk }
		public DrawTarget target;
		public bool makeChunk;

		byte NearestPalette(Color color)
		{
			if (color.A < 16)
				return 0;
			int best = 0;
			int bestDist = int.MaxValue;
			for (int i = 0; i < 64; i++)
			{
				Color pal = LevelData.PaletteToColor(i / 16, i % 16, false);
				int dr = color.R - pal.R;
				int dg = color.G - pal.G;
				int db = color.B - pal.B;
				int dist = dr * dr + dg * dg + db * db;
				if (dist < bestDist)
				{
					bestDist = dist;
					best = i;
					if (dist == 0)
						break;
				}
			}
			return (byte)best;
		}

		ToolStripButton selectToolStripButton;
		Rectangle selection = Rectangle.Empty;
		bool selecting;
		Point selAnchor;
		static byte[] clip;
		static int clipW, clipH;

		enum Tool { Pencil, Fill, Select, Scale, Eraser, Dropper, Wand }

		void SetClipboardImage(Bitmap source)
		{
			if (source == null)
				return;
			Bitmap copy = CloneArgb(source, true);
			try
			{
				using (MemoryStream png = new MemoryStream())
				{
					copy.Save(png, ImageFormat.Png);
					MemoryStream held = new MemoryStream(png.ToArray());
					DataObject data = new DataObject();
					data.SetData("PNG", false, held);
					data.SetData(DataFormats.Bitmap, true, copy);
					Clipboard.SetDataObject(data, true);
				}
			}
			catch (Exception)
			{
				copy.Dispose();
			}
		}

		Bitmap ReadClipboardBitmap()
		{
			try
			{
				IDataObject data = Clipboard.GetDataObject();
				if (data == null)
					return null;
				foreach (string format in data.GetFormats())
				{
					try
					{
						if (format.IndexOf("PNG", StringComparison.OrdinalIgnoreCase) < 0)
							continue;
						Bitmap png = BitmapFromData(data.GetData(format, false));
						if (png != null)
							return png;
					}
					catch (Exception)
					{
					}
				}
				foreach (string format in data.GetFormats())
				{
					try
					{
						Bitmap png = BitmapFromData(data.GetData(format, false));
						if (png != null)
							return png;
					}
					catch (Exception)
					{
					}
				}
				if (data.GetDataPresent(DataFormats.Dib))
				{
					Bitmap dib = BitmapFromDib(data.GetData(DataFormats.Dib) as MemoryStream);
					if (dib != null)
						return dib;
				}
				if (Clipboard.ContainsImage())
				{
					using (Image raw = Clipboard.GetImage())
						if (raw != null)
							return CloneArgb(raw, false);
				}
			}
			catch (Exception)
			{
			}
			return null;
		}

		static Bitmap BitmapFromData(object raw)
		{
			byte[] bytes = null;
			if (raw is byte[] buffer)
				bytes = buffer;
			else if (raw is Stream stream)
			{
				if (stream.CanSeek)
					stream.Position = 0;
				using (MemoryStream copy = new MemoryStream())
				{
					stream.CopyTo(copy);
					bytes = copy.ToArray();
				}
			}
			if (bytes == null)
				return null;
			int start = -1;
			for (int i = 0; i + 8 < bytes.Length; i++)
			{
				if (bytes[i] == 0x89 && bytes[i + 1] == 0x50 && bytes[i + 2] == 0x4E && bytes[i + 3] == 0x47)
				{
					start = i;
					break;
				}
				if (i > 64)
					break;
			}
			if (start < 0)
				return null;
			using (MemoryStream png = new MemoryStream(bytes, start, bytes.Length - start))
			using (Image image = Image.FromStream(png))
				return CloneArgb(image, true);
		}

		static Bitmap BitmapFromDib(MemoryStream stream)
		{
			if (stream == null)
				return null;
			byte[] dib = stream.ToArray();
			if (dib.Length < 40)
				return null;
			int header = BitConverter.ToInt32(dib, 0);
			int width = BitConverter.ToInt32(dib, 4);
			int height = BitConverter.ToInt32(dib, 8);
			short planes = BitConverter.ToInt16(dib, 12);
			short bpp = BitConverter.ToInt16(dib, 14);
			if (planes != 1 || bpp != 32 || width <= 0 || width > 4096 || header < 40 || header > dib.Length)
				return null;
			bool bottomUp = height > 0;
			if (height < 0)
				height = -height;
			if (height > 4096)
				return null;
			int offset = header;
			int stride = width * 4;
			if (offset + stride * height > dib.Length)
				return null;
			Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
			BitmapData bits = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
			bool anyAlpha = false;
			for (int y = 0; y < height; y++)
			{
				int src = offset + (bottomUp ? height - 1 - y : y) * stride;
				byte[] row = new byte[stride];
				Buffer.BlockCopy(dib, src, row, 0, stride);
				for (int x = 3; x < stride; x += 4)
					if (row[x] != 0)
						anyAlpha = true;
				System.Runtime.InteropServices.Marshal.Copy(row, 0, bits.Scan0 + y * bits.Stride, stride);
			}
			bmp.UnlockBits(bits);
			if (!anyAlpha)
			{
				bmp.Dispose();
				return null;
			}
			return bmp;
		}

		static Bitmap CloneArgb(Image source, bool keepAlpha)
		{
			Bitmap copy = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
			using (Graphics g = Graphics.FromImage(copy))
			{
				g.Clear(Color.Transparent);
				g.CompositingMode = CompositingMode.SourceCopy;
				g.DrawImage(source, 0, 0, source.Width, source.Height);
			}
			if (!keepAlpha)
				ForceOpaque(copy);
			return copy;
		}

		static void ForceOpaque(Bitmap bmp)
		{
			BitmapData bits = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
			byte[] pixels = new byte[Math.Abs(bits.Stride) * bmp.Height];
			System.Runtime.InteropServices.Marshal.Copy(bits.Scan0, pixels, 0, pixels.Length);
			for (int i = 3; i < pixels.Length; i += 4)
				pixels[i] = 255;
			System.Runtime.InteropServices.Marshal.Copy(pixels, 0, bits.Scan0, pixels.Length);
			bmp.UnlockBits(bits);
		}
	}

	public class QuietPanel : Panel
	{
		public QuietPanel()
		{
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
			UpdateStyles();
		}

		protected override void OnPaintBackground(PaintEventArgs e)
		{
		}
	}
}

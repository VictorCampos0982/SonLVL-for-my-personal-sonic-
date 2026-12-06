using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using SonicRetro.SonLVL.API;

namespace SonicRetro.SonLVL.GUI
{
	public partial class DrawTileDialog
	{
		class ChunkLayer
		{
			public string Name;
			public Bitmap Image;
			public Rectangle Bounds;
			public bool Visible = true;
		}

		enum DragKind { None, Move, N, S, E, W, NE, NW, SE, SW }

		bool chunkMode;
		bool[] hidden;
		bool[] selectionMask;
		bool selectionFloating;
		bool movingSelection;
		Bitmap selectionImage;
		Point moveAnchor;
		Point moveOrigin;
		ToolStripButton wandButton;
		List<ChunkLayer> layers = new List<ChunkLayer>();
		int activeLayer = -1;
		int layerSerial;
		Bitmap paint;
		DragKind drag = DragKind.None;
		Point dragStart;
		Rectangle dragBounds;
		bool refreshingLayers;
		Panel layerHost;
		ListBox layerList;
		ToolStripButton scaleButton;
		ToolStripButton eraserButton;
		ToolStripButton dropperButton;

		void BuildChunkTools()
		{
			scaleButton = new ToolStripButton("Seta")
			{
				DisplayStyle = ToolStripItemDisplayStyle.Text,
				ToolTipText = "Seta. Clique na imagem para selecionar. Arraste para mover. Arraste as alças para redimensionar. Ctrl+X recorta, Ctrl+C copia, Ctrl+V cola.",
				Enabled = false
			};
			scaleButton.Click += (s, ev) => SetTool(Tool.Scale);
			eraserButton = new ToolStripButton("Borracha")
			{
				DisplayStyle = ToolStripItemDisplayStyle.Text,
				ToolTipText = "Borracha. Apaga um pixel e deixa transparente."
			};
			eraserButton.Click += (s, ev) => SetTool(Tool.Eraser);
			dropperButton = new ToolStripButton("Got")
			{
				DisplayStyle = ToolStripItemDisplayStyle.Text,
				ToolTipText = "Conta-gotas. Pega a cor da paleta mais próxima."
			};
			dropperButton.Click += (s, ev) => SetTool(Tool.Dropper);
			wandButton = new ToolStripButton("Var")
			{
				DisplayStyle = ToolStripItemDisplayStyle.Text,
				ToolTipText = "Varinha. Seleciona a área ligada da mesma cor. Borracha e Cor só mexem dentro da seleção."
			};
			wandButton.Click += (s, ev) => SetTool(Tool.Wand);
			toolStrip1.Items.Insert(0, scaleButton);
			toolStrip1.Items.Insert(2, eraserButton);
			Label eraserCaption = new Label();
			eraserCaption.Text = "Borracha";
			eraserCaption.AutoSize = true;
			eraserCaption.Location = new Point(120, 8);
			NumericUpDown eraserBox = new NumericUpDown();
			eraserBox.Minimum = 1;
			eraserBox.Maximum = 32;
			eraserBox.Value = 1;
			eraserBox.Width = 48;
			eraserBox.Location = new Point(180, 4);
			eraserBox.ValueChanged += (s, ev) =>
			{
				eraserSize = (int)eraserBox.Value;
				TilePicture.Invalidate();
			};
			Button eraserShape = new Button();
			eraserShape.Text = "Quadrada";
			eraserShape.AutoSize = true;
			eraserShape.Location = new Point(234, 3);
			eraserShape.Click += (s, ev) =>
			{
				eraserRound = !eraserRound;
				eraserShape.Text = eraserRound ? "Redonda" : "Quadrada";
				TilePicture.Invalidate();
			};
			panel2.Controls.Add(eraserCaption);
			panel2.Controls.Add(eraserBox);
			panel2.Controls.Add(eraserShape);
			toolStrip1.Items.Add(dropperButton);
			toolStrip1.Items.Add(wandButton);

			layerHost = new Panel { Width = 156, Dock = DockStyle.Right, Visible = false };
			Label caption = new Label
			{
				Dock = DockStyle.Top,
				Height = 32,
				Text = "Camadas. A grade de 16×16 é o bloco."
			};
			FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 58 };
			Button up = new Button { Text = "Subir", Width = 64 };
			Button down = new Button { Text = "Descer", Width = 64 };
			Button fix = new Button { Text = "Fixar", Width = 64 };
			Button del = new Button { Text = "Apagar", Width = 64 };
			up.Click += (s, ev) => MoveActiveLayer(1);
			down.Click += (s, ev) => MoveActiveLayer(-1);
			fix.Click += (s, ev) => BakeActiveLayer();
			del.Click += (s, ev) => RemoveActiveLayer();
			buttons.Controls.Add(up);
			buttons.Controls.Add(down);
			buttons.Controls.Add(fix);
			buttons.Controls.Add(del);
			layerList = new ListBox { Dock = DockStyle.Fill };
			layerList.SelectedIndexChanged += LayerList_SelectedIndexChanged;
			layerList.DoubleClick += (s, ev) => ToggleActiveVisible();
			layerHost.Controls.Add(layerList);
			layerHost.Controls.Add(buttons);
			layerHost.Controls.Add(caption);
			panel5.Controls.Add(layerHost);
			layerHost.BringToFront();
		}

		void SetTool(Tool next)
		{
			tool = next;
			pencilToolStripButton.Checked = next == Tool.Pencil;
			fillToolStripButton.Checked = next == Tool.Fill;
			selectToolStripButton.Checked = next == Tool.Select;
			if (scaleButton != null)
				scaleButton.Checked = next == Tool.Scale;
			if (eraserButton != null)
				eraserButton.Checked = next == Tool.Eraser;
			if (dropperButton != null)
				dropperButton.Checked = next == Tool.Dropper;
			if (wandButton != null)
				wandButton.Checked = next == Tool.Wand;
			if (next != Tool.Select && next != Tool.Wand)
				CommitFloating();
			if (next == Tool.Pencil && pencilcur != null)
				TilePicture.Cursor = pencilcur;
			else if (next == Tool.Fill && fillcur != null)
				TilePicture.Cursor = fillcur;
			else if (next == Tool.Scale)
				TilePicture.Cursor = Cursors.SizeAll;
			else
				TilePicture.Cursor = Cursors.Cross;
		}

		void EnterChunkMode()
		{
			chunkMode = true;
			Text = "SonLVL - Chunk " + tile.Width + "×" + tile.Height + " travado";
			FormBorderStyle = FormBorderStyle.Sizable;
			MaximizeBox = true;
			if (layerHost != null)
				layerHost.Visible = true;
			if (scaleButton != null)
				scaleButton.Enabled = true;
			if (ClientSize.Width < 700)
				ClientSize = new Size(780, Math.Max(ClientSize.Height, 640));
			if (paint != null && (paint.Width != tile.Width || paint.Height != tile.Height))
			{
				paint.Dispose();
				paint = null;
			}
			if (paint == null)
				paint = new Bitmap(tile.Width, tile.Height, PixelFormat.Format32bppArgb);
			hidden = new bool[tile.Width * tile.Height];
			fillToolStripButton.Text = "Cor";
			fillToolStripButton.DisplayStyle = ToolStripItemDisplayStyle.Text;
			fillToolStripButton.ToolTipText = "Apaga só a cor escolhida na paleta. O resto fica.";
			int zoom = Math.Max(1, (int)numericUpDown1.Value);
			TilePicture.Size = new Size(tile.Width * 3 * zoom, tile.Height * 3 * zoom);
			DrawTile();
			CenterCanvas();
		}

		void SwitchToChunkCanvas()
		{
			int width = LevelData.Level.ChunkWidth;
			int height = LevelData.Level.ChunkHeight;
			tile = new BitmapBits(width, height);
			makeChunk = true;
			EnterChunkMode();
			if (numericUpDown1.Value != 1)
				numericUpDown1.Value = 1;
			else
				CenterCanvas();
		}

		void AddImageLayer(Bitmap image)
		{
			int width = image.Width;
			int height = image.Height;
			if (width > tile.Width || height > tile.Height)
			{
				double scale = Math.Min(tile.Width / (double)width, tile.Height / (double)height);
				width = Math.Max(1, (int)Math.Round(width * scale));
				height = Math.Max(1, (int)Math.Round(height * scale));
			}
			layerSerial++;
			layers.Add(new ChunkLayer
			{
				Name = "Camada " + layerSerial,
				Image = image,
				Bounds = new Rectangle(0, 0, width, height)
			});
			activeLayer = layers.Count - 1;
			SetTool(Tool.Scale);
			RefreshLayerList();
			DrawTile();
		}

		void PlaceLayer(Bitmap image)
		{
			int x = image.Width <= tile.Width ? (tile.Width - image.Width) / 2 : 0;
			int y = image.Height <= tile.Height ? (tile.Height - image.Height) / 2 : 0;
			layerSerial++;
			layers.Add(new ChunkLayer
			{
				Name = "Camada " + layerSerial,
				Image = image,
				Bounds = new Rectangle(x, y, image.Width, image.Height)
			});
			activeLayer = layers.Count - 1;
			selection = Rectangle.Empty;
			RefreshLayerList();
			SetTool(Tool.Scale);
			DrawTile();
		}

		void RefreshLayerList()
		{
			if (layerList == null)
				return;
			refreshingLayers = true;
			layerList.Items.Clear();
			for (int i = layers.Count - 1; i >= 0; i--)
				layerList.Items.Add((layers[i].Visible ? "ver " : "oculto ") + layers[i].Name);
			if (activeLayer >= 0 && activeLayer < layers.Count)
				layerList.SelectedIndex = layers.Count - 1 - activeLayer;
			refreshingLayers = false;
		}

		void LayerList_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (refreshingLayers || layerList.SelectedIndex < 0)
				return;
			activeLayer = layers.Count - 1 - layerList.SelectedIndex;
			DrawTile();
		}

		void ToggleActiveVisible()
		{
			if (activeLayer < 0 || activeLayer >= layers.Count)
				return;
			layers[activeLayer].Visible = !layers[activeLayer].Visible;
			RefreshLayerList();
			DrawTile();
		}

		void MoveActiveLayer(int direction)
		{
			if (activeLayer < 0)
				return;
			int next = activeLayer + direction;
			if (next < 0 || next >= layers.Count)
				return;
			ChunkLayer layer = layers[activeLayer];
			layers.RemoveAt(activeLayer);
			layers.Insert(next, layer);
			activeLayer = next;
			RefreshLayerList();
			DrawTile();
		}

		void RemoveActiveLayer()
		{
			if (activeLayer < 0 || activeLayer >= layers.Count)
				return;
			layers[activeLayer].Image.Dispose();
			layers.RemoveAt(activeLayer);
			if (activeLayer >= layers.Count)
				activeLayer = layers.Count - 1;
			RefreshLayerList();
			DrawTile();
		}

		void BakeActiveLayer()
		{
			if (activeLayer < 0 || activeLayer >= layers.Count)
				return;
			ChunkLayer layer = layers[activeLayer];
			if (layer.Visible)
				Stamp(layer.Image, layer.Bounds, tile);
			RemoveActiveLayer();
		}

		void FlattenIntoTile()
		{
			CommitFloating();
			if (hidden != null)
				for (int i = 0; i < hidden.Length && i < tile.Width * tile.Height; i++)
					if (hidden[i])
						tile[i % tile.Width, i / tile.Width] = 0;
			foreach (ChunkLayer layer in layers)
				if (layer.Visible && layer.Image != null)
					Stamp(layer.Image, layer.Bounds, tile);
			if (paint != null)
				Stamp(paint, new Rectangle(0, 0, paint.Width, paint.Height), tile);
		}

		void Stamp(Bitmap image, Rectangle bounds, BitmapBits dest)
		{
			if (bounds.Width < 1 || bounds.Height < 1)
				return;
			int x0 = Math.Max(0, bounds.X);
			int y0 = Math.Max(0, bounds.Y);
			int x1 = Math.Min(dest.Width, bounds.Right);
			int y1 = Math.Min(dest.Height, bounds.Bottom);
			for (int y = y0; y < y1; y++)
				for (int x = x0; x < x1; x++)
				{
					int sx = (x - bounds.X) * image.Width / bounds.Width;
					int sy = (y - bounds.Y) * image.Height / bounds.Height;
					if (sx < 0)
						sx = 0;
					if (sy < 0)
						sy = 0;
					if (sx >= image.Width)
						sx = image.Width - 1;
					if (sy >= image.Height)
						sy = image.Height - 1;
					Color color = image.GetPixel(sx, sy);
					if (color.A >= 16)
						dest[x, y] = NearestPalette(color);
				}
		}

		bool ChunkMouseDown(MouseEventArgs e)
		{
			if (tool == Tool.Select)
			{
				Point raw = CellAt(e.Location, false);
				TilePicture.Capture = true;
				if (selection.Width > 0 && MaskAt(raw.X, raw.Y))
				{
					BeginContentMove(raw);
					return true;
				}
				CommitFloating();
				selecting = true;
				selAnchor = raw;
				selectionMask = null;
				selection = new Rectangle(raw.X, raw.Y, 1, 1);
				DrawTile();
				return true;
			}
			if (tool == Tool.Wand)
			{
				CommitFloating();
				MagicWand(CellAt(e.Location));
				DrawTile();
				return true;
			}
			Point cell = CellAt(e.Location);
			if (tool == Tool.Scale)
			{
				drag = HitHandle(e.Location);
				if (drag == DragKind.None)
				{
					int hit = HitLayer(cell);
					if (hit < 0)
						return true;
					activeLayer = hit;
					drag = DragKind.Move;
					RefreshLayerList();
				}
				dragStart = CellAt(e.Location, false);
				dragBounds = layers[activeLayer].Bounds;
				TilePicture.Capture = true;
				DrawTile();
				return true;
			}
			if (tool == Tool.Dropper)
			{
				PickColor(Sample(cell.X, cell.Y));
				return true;
			}
			if (tool == Tool.Pencil)
			{
				PaintCell(cell, false);
				lastpoint = cell;
				return true;
			}
			if (tool == Tool.Eraser)
			{
				EraseBrush(cell.X, cell.Y);
				lastpoint = cell;
				DrawTile();
				return true;
			}
			if (tool == Tool.Fill)
			{
				EraseSelectedColor();
				DrawTile();
				return true;
			}
			return false;
		}

		bool ChunkMouseMove(MouseEventArgs e)
		{
			if (selecting && tool == Tool.Select)
			{
				Point raw = CellAt(e.Location, false);
				int x1 = Math.Min(selAnchor.X, raw.X);
				int y1 = Math.Min(selAnchor.Y, raw.Y);
				int x2 = Math.Max(selAnchor.X, raw.X);
				int y2 = Math.Max(selAnchor.Y, raw.Y);
				selection = new Rectangle(x1, y1, x2 - x1 + 1, y2 - y1 + 1);
				DrawMove();
				return true;
			}
			if (movingSelection)
			{
				UpdateContentMove(CellAt(e.Location, false));
				return true;
			}
			if (drag != DragKind.None && activeLayer >= 0)
			{
				Rectangle before = layers[activeLayer].Bounds;
				ApplyDrag(CellAt(e.Location, false));
				if (layers[activeLayer].Bounds != before)
					DrawMove();
				return true;
			}
			if (tool == Tool.Pencil || tool == Tool.Eraser)
			{
				Point cell = CellAt(e.Location);
				PaintLine(lastpoint, cell, tool == Tool.Eraser);
				lastpoint = cell;
				DrawTile();
				return true;
			}
			return false;
		}

		void ApplyDrag(Point cell)
		{
			int dx = cell.X - dragStart.X;
			int dy = cell.Y - dragStart.Y;
			Rectangle bounds = dragBounds;
			switch (drag)
			{
				case DragKind.Move:
					bounds.X += dx;
					bounds.Y += dy;
					break;
				case DragKind.E:
				case DragKind.NE:
				case DragKind.SE:
					bounds.Width = Math.Max(1, dragBounds.Width + dx);
					break;
				case DragKind.W:
				case DragKind.NW:
				case DragKind.SW:
					bounds.Width = Math.Max(1, dragBounds.Width - dx);
					bounds.X = dragBounds.Right - bounds.Width;
					break;
			}
			switch (drag)
			{
				case DragKind.S:
				case DragKind.SE:
				case DragKind.SW:
					bounds.Height = Math.Max(1, dragBounds.Height + dy);
					break;
				case DragKind.N:
				case DragKind.NE:
				case DragKind.NW:
					bounds.Height = Math.Max(1, dragBounds.Height - dy);
					bounds.Y = dragBounds.Bottom - bounds.Height;
					break;
			}
			if ((Control.ModifierKeys & Keys.Shift) == Keys.Shift && drag != DragKind.Move && layers[activeLayer].Image != null)
			{
				float aspect = layers[activeLayer].Image.Width / (float)Math.Max(1, layers[activeLayer].Image.Height);
				bounds.Height = Math.Max(1, (int)Math.Round(bounds.Width / aspect));
				if (drag == DragKind.N || drag == DragKind.NE || drag == DragKind.NW)
					bounds.Y = dragBounds.Bottom - bounds.Height;
				if (drag == DragKind.W || drag == DragKind.NW || drag == DragKind.SW)
					bounds.X = dragBounds.Right - bounds.Width;
			}
			layers[activeLayer].Bounds = bounds;
		}

		DragKind HitHandle(Point screen)
		{
			if (activeLayer < 0)
				return DragKind.None;
			Rectangle box = ScreenRect(layers[activeLayer].Bounds);
			Point[] points = new Point[]
			{
				new Point(box.Left, box.Top),
				new Point(box.Right, box.Top),
				new Point(box.Left, box.Bottom),
				new Point(box.Right, box.Bottom),
				new Point(box.Left + box.Width / 2, box.Top),
				new Point(box.Left + box.Width / 2, box.Bottom),
				new Point(box.Left, box.Top + box.Height / 2),
				new Point(box.Right, box.Top + box.Height / 2)
			};
			DragKind[] kinds = { DragKind.NW, DragKind.NE, DragKind.SW, DragKind.SE, DragKind.N, DragKind.S, DragKind.W, DragKind.E };
			for (int i = 0; i < points.Length; i++)
				if (Math.Abs(screen.X - points[i].X) <= 6 && Math.Abs(screen.Y - points[i].Y) <= 6)
					return kinds[i];
			return DragKind.None;
		}

		int HitLayer(Point cell)
		{
			for (int i = layers.Count - 1; i >= 0; i--)
				if (layers[i].Visible && layers[i].Bounds.Contains(cell))
					return i;
			return -1;
		}

		Rectangle ScreenRect(Rectangle bounds)
		{
			int zoom = Math.Max(1, (int)numericUpDown1.Value);
			Point origin = chunkMode ? new Point(-tile.Width, -tile.Height) : Point.Empty;
			return new Rectangle((bounds.X - origin.X) * zoom, (bounds.Y - origin.Y) * zoom, Math.Max(1, bounds.Width * zoom), Math.Max(1, bounds.Height * zoom));
		}

		Color PaletteColor(bool erase)
		{
			if (erase)
				return Color.FromArgb(0, 0, 0, 0);
			Color color = LevelData.PaletteToColor(selectedColor.Y, selectedColor.X, false);
			return Color.FromArgb(255, color);
		}

		void PaintCell(Point cell, bool erase)
		{
			if (chunkMode && !Allows(cell.X, cell.Y))
				return;
			if (erase)
			{
				EraseTop(cell.X, cell.Y);
				DrawTile();
				return;
			}
			if (paint == null || cell.X < 0 || cell.Y < 0 || cell.X >= paint.Width || cell.Y >= paint.Height)
				return;
			paint.SetPixel(cell.X, cell.Y, PaletteColor(false));
			DrawTile();
		}

		void PaintLine(Point from, Point to, bool erase)
		{
			int steps = Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y));
			if (erase)
			{
				if (steps < 1)
					EraseBrush(to.X, to.Y);
				else
					for (int i = 0; i <= steps; i++)
						EraseBrush(from.X + (to.X - from.X) * i / steps, from.Y + (to.Y - from.Y) * i / steps);
				return;
			}
			if (steps < 1)
			{
				PaintCell(to, false);
				return;
			}
			for (int i = 0; i <= steps; i++)
			{
				int x = from.X + (to.X - from.X) * i / steps;
				int y = from.Y + (to.Y - from.Y) * i / steps;
				if (paint != null && x >= 0 && y >= 0 && x < paint.Width && y < paint.Height)
					paint.SetPixel(x, y, PaletteColor(false));
			}
		}

		void EraseTop(int x, int y)
		{
			if (!Allows(x, y))
				return;
			if (selectionFloating && selectionImage != null)
			{
				int sx = x - selection.X;
				int sy = y - selection.Y;
				if (sx >= 0 && sy >= 0 && sx < selectionImage.Width && sy < selectionImage.Height)
				{
					Color color = selectionImage.GetPixel(sx, sy);
					selectionImage.SetPixel(sx, sy, Color.FromArgb(0, color));
				}
				return;
			}
			for (int i = layers.Count - 1; i >= 0; i--)
			{
				ChunkLayer layer = layers[i];
				if (!layer.Visible || layer.Image == null || layer.Bounds.Width < 1 || layer.Bounds.Height < 1 || !layer.Bounds.Contains(x, y))
					continue;
				if (!CellHasInk(layer, x, y))
					continue;
				ClearLayerCell(layer, x, y);
				return;
			}
			if (paint != null && x >= 0 && y >= 0 && x < paint.Width && y < paint.Height && paint.GetPixel(x, y).A >= 16)
			{
				paint.SetPixel(x, y, Color.FromArgb(0, 0, 0, 0));
				return;
			}
			if (hidden != null && x >= 0 && y >= 0 && x < tile.Width && y < tile.Height)
			{
				hidden[y * tile.Width + x] = true;
				tile[x, y] = 0;
			}
		}

		int eraserSize = 1;
		bool eraserRound;
		bool eraserHoverOn;
		Point eraserHover;

		void DrawEraserOutline(Graphics g)
		{
			int zoom = Math.Max(1, (int)numericUpDown1.Value);
			int size = Math.Max(1, eraserSize);
			int ox = size / 2;
			Point origin = chunkMode ? new Point(-tile.Width, -tile.Height) : Point.Empty;
			int left = (eraserHover.X - ox - origin.X) * zoom;
			int top = (eraserHover.Y - ox - origin.Y) * zoom;
			int side = Math.Max(1, size * zoom - 1);
			using (Pen pen = new Pen(Color.Black, 2))
			{
				if (eraserRound && size > 1)
					g.DrawEllipse(pen, left, top, side, side);
				else
					g.DrawRectangle(pen, left, top, side, side);
			}
		}

		void EraseBrush(int cx, int cy)
		{
			int size = Math.Max(1, eraserSize);
			int ox = size / 2;
			double limit = (size / 2.0) * (size / 2.0);
			for (int dy = 0; dy < size; dy++)
				for (int dx = 0; dx < size; dx++)
				{
					if (eraserRound && size > 1)
					{
						double px = dx - (size - 1) / 2.0;
						double py = dy - (size - 1) / 2.0;
						if (px * px + py * py > limit)
							continue;
					}
					EraseTop(cx + dx - ox, cy + dy - ox);
				}
		}

		bool CellHasInk(ChunkLayer layer, int x, int y)
		{
			int x0, y0, x1, y1;
			LayerCell(layer, x, y, out x0, out y0, out x1, out y1);
			for (int sy = y0; sy < y1; sy++)
				for (int sx = x0; sx < x1; sx++)
					if (layer.Image.GetPixel(sx, sy).A >= 16)
						return true;
			return false;
		}

		void ClearLayerCell(ChunkLayer layer, int x, int y)
		{
			int x0, y0, x1, y1;
			LayerCell(layer, x, y, out x0, out y0, out x1, out y1);
			for (int sy = y0; sy < y1; sy++)
				for (int sx = x0; sx < x1; sx++)
				{
					Color color = layer.Image.GetPixel(sx, sy);
					layer.Image.SetPixel(sx, sy, Color.FromArgb(0, color));
				}
		}

		void LayerCell(ChunkLayer layer, int x, int y, out int x0, out int y0, out int x1, out int y1)
		{
			x0 = (x - layer.Bounds.X) * layer.Image.Width / layer.Bounds.Width;
			y0 = (y - layer.Bounds.Y) * layer.Image.Height / layer.Bounds.Height;
			x1 = (x + 1 - layer.Bounds.X) * layer.Image.Width / layer.Bounds.Width;
			y1 = (y + 1 - layer.Bounds.Y) * layer.Image.Height / layer.Bounds.Height;
			if (x0 < 0) x0 = 0;
			if (y0 < 0) y0 = 0;
			if (x1 <= x0) x1 = x0 + 1;
			if (y1 <= y0) y1 = y0 + 1;
			if (x0 >= layer.Image.Width) x0 = layer.Image.Width - 1;
			if (y0 >= layer.Image.Height) y0 = layer.Image.Height - 1;
			if (x1 > layer.Image.Width) x1 = layer.Image.Width;
			if (y1 > layer.Image.Height) y1 = layer.Image.Height;
		}

		void EraseSelectedColor()
		{
			byte chosen = SelectedIndex();
			if (selectionFloating && selectionImage != null)
			{
				for (int y = 0; y < selectionImage.Height; y++)
					for (int x = 0; x < selectionImage.Width; x++)
					{
						if (selectionMask != null && !selectionMask[y * selection.Width + x])
							continue;
						Color color = selectionImage.GetPixel(x, y);
						if (color.A >= 16 && NearestPalette(color) == chosen)
							selectionImage.SetPixel(x, y, Color.FromArgb(0, color));
					}
				return;
			}
			foreach (ChunkLayer layer in layers)
			{
				if (layer.Image == null)
					continue;
				for (int y = 0; y < layer.Image.Height; y++)
					for (int x = 0; x < layer.Image.Width; x++)
					{
						Color color = layer.Image.GetPixel(x, y);
						int cx = layer.Bounds.X + x * layer.Bounds.Width / Math.Max(1, layer.Image.Width);
						int cy = layer.Bounds.Y + y * layer.Bounds.Height / Math.Max(1, layer.Image.Height);
						if (color.A >= 16 && NearestPalette(color) == chosen && Allows(cx, cy))
							layer.Image.SetPixel(x, y, Color.FromArgb(0, color));
					}
			}
			if (paint != null)
				for (int y = 0; y < paint.Height; y++)
					for (int x = 0; x < paint.Width; x++)
					{
						Color color = paint.GetPixel(x, y);
						if (color.A >= 16 && NearestPalette(color) == chosen && Allows(x, y))
							paint.SetPixel(x, y, Color.FromArgb(0, color));
					}
			if (hidden != null)
				for (int y = 0; y < tile.Height; y++)
					for (int x = 0; x < tile.Width; x++)
						if (tile[x, y] == chosen && Allows(x, y))
							hidden[y * tile.Width + x] = true;
		}

		Color Sample(int x, int y)
		{
			if (paint != null && x >= 0 && y >= 0 && x < paint.Width && y < paint.Height)
			{
				Color painted = paint.GetPixel(x, y);
				if (painted.A >= 16)
					return painted;
			}
			for (int i = layers.Count - 1; i >= 0; i--)
			{
				ChunkLayer layer = layers[i];
				if (!layer.Visible || layer.Image == null || !layer.Bounds.Contains(x, y) || layer.Bounds.Width < 1 || layer.Bounds.Height < 1)
					continue;
				int sx = (x - layer.Bounds.X) * layer.Image.Width / layer.Bounds.Width;
				int sy = (y - layer.Bounds.Y) * layer.Image.Height / layer.Bounds.Height;
				if (sx < 0)
					sx = 0;
				if (sy < 0)
					sy = 0;
				if (sx >= layer.Image.Width)
					sx = layer.Image.Width - 1;
				if (sy >= layer.Image.Height)
					sy = layer.Image.Height - 1;
				Color color = layer.Image.GetPixel(sx, sy);
				if (color.A >= 16)
					return color;
			}
			if (x < 0 || y < 0 || x >= tile.Width || y >= tile.Height)
				return Color.Transparent;
			if (hidden != null && hidden[y * tile.Width + x])
				return Color.Transparent;
			byte index = tile[x, y];
			return LevelData.PaletteToColor(index / 16, index % 16, false);
		}

		void PickColor(Color color)
		{
			byte index = NearestPalette(color);
			selectedColor = new Point(index % 16, index / 16);
			PalettePanel.Invalidate();
		}

		Bitmap stillCache;
		bool stillDirty = true;
		int stillExclude = -2;

		void DrawChunk(Graphics dest)
		{
			int zoom = Math.Max(1, (int)numericUpDown1.Value);
			int viewW = tile.Width * 3;
			int viewH = tile.Height * 3;
			int exclude = drag != DragKind.None && activeLayer >= 0 && activeLayer < layers.Count ? activeLayer : -1;
			if (stillCache == null || stillDirty || stillExclude != exclude || stillCache.Width != viewW || stillCache.Height != viewH)
			{
				BuildStill(viewW, viewH, exclude);
				stillExclude = exclude;
				stillDirty = false;
			}
			dest.InterpolationMode = InterpolationMode.NearestNeighbor;
			dest.PixelOffsetMode = PixelOffsetMode.None;
			dest.CompositingQuality = CompositingQuality.HighSpeed;
			Blit(dest, stillCache, new Rectangle(0, 0, viewW * zoom, viewH * zoom));
			if (exclude >= 0)
			{
				ChunkLayer layer = layers[exclude];
				if (layer.Visible && layer.Image != null && layer.Bounds.Width > 0 && layer.Bounds.Height > 0)
					Blit(dest, layer.Image, ScreenRect(layer.Bounds));
			}
			if (movingSelection)
				for (int i = 0; i < movedLayers.Count; i++)
					if (movedLayers[i].Visible && movedLayers[i].Image != null)
						Blit(dest, movedLayers[i].Image, ScreenRect(movedLayers[i].Bounds));
			if (selectionFloating && selectionImage != null)
				Blit(dest, selectionImage, ScreenRect(selection));
			Graphics tileGfx = dest;
			Point origin = new Point(-tile.Width, -tile.Height);
			int left = -origin.X * zoom;
			int top = -origin.Y * zoom;
			using (Pen tilePen = new Pen(Color.FromArgb(70, Color.White)))
			using (Pen blockPen = new Pen(Color.FromArgb(180, Color.Yellow)))
			{
				for (int x = 0; x <= tile.Width; x += 8)
				{
					Pen pen = x % 16 == 0 ? blockPen : tilePen;
					tileGfx.DrawLine(pen, left + x * zoom, top, left + x * zoom, top + tile.Height * zoom);
				}
				for (int y = 0; y <= tile.Height; y += 8)
				{
					Pen pen = y % 16 == 0 ? blockPen : tilePen;
					tileGfx.DrawLine(pen, left, top + y * zoom, left + tile.Width * zoom, top + y * zoom);
				}
			}
			tileGfx.DrawRectangle(Pens.Red, left, top, tile.Width * zoom - 1, tile.Height * zoom - 1);
			if (activeLayer >= 0 && activeLayer < layers.Count)
			{
				Rectangle box = ScreenRect(layers[activeLayer].Bounds);
				tileGfx.DrawRectangle(Pens.Cyan, box.X, box.Y, Math.Max(1, box.Width - 1), Math.Max(1, box.Height - 1));
				Point[] points = new Point[]
				{
					new Point(box.Left, box.Top),
					new Point(box.Right, box.Top),
					new Point(box.Left, box.Bottom),
					new Point(box.Right, box.Bottom),
					new Point(box.Left + box.Width / 2, box.Top),
					new Point(box.Left + box.Width / 2, box.Bottom),
					new Point(box.Left, box.Top + box.Height / 2),
					new Point(box.Right, box.Top + box.Height / 2)
				};
				foreach (Point point in points)
					tileGfx.FillRectangle(Brushes.White, point.X - 3, point.Y - 3, 6, 6);
			}
			if (selection.Width > 0 && selection.Height > 0)
			{
				using (Pen ants = new Pen(Color.White) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
					tileGfx.DrawRectangle(ants, left + selection.X * zoom, top + selection.Y * zoom, Math.Max(1, selection.Width * zoom - 1), Math.Max(1, selection.Height * zoom - 1));
			}
		}

		void BuildStill(int viewW, int viewH, int exclude)
		{
			if (stillCache != null)
				stillCache.Dispose();
			stillCache = new Bitmap(viewW, viewH, PixelFormat.Format32bppArgb);
			Point origin = new Point(-tile.Width, -tile.Height);
			Rectangle canvas = new Rectangle(-origin.X, -origin.Y, tile.Width, tile.Height);
			using (Graphics g = Graphics.FromImage(stillCache))
			{
				g.InterpolationMode = InterpolationMode.NearestNeighbor;
				g.PixelOffsetMode = PixelOffsetMode.None;
				g.CompositingMode = CompositingMode.SourceOver;
				g.Clear(Color.DimGray);
				g.SetClip(canvas);
				FillChecker(g, canvas);
				using (Bitmap baseBmp = tile.ToBitmap(LevelData.BmpPal))
					Blit(g, baseBmp, canvas);
				if (paint != null)
					Blit(g, paint, canvas);
				g.ResetClip();
				for (int i = 0; i < layers.Count; i++)
				{
					if (i == exclude)
						continue;
					if (movingSelection && movedLayers.Contains(layers[i]))
						continue;
					ChunkLayer layer = layers[i];
					if (layer.Visible && layer.Image != null && layer.Bounds.Width > 0 && layer.Bounds.Height > 0)
						Blit(g, layer.Image, new Rectangle(layer.Bounds.X - origin.X, layer.Bounds.Y - origin.Y, layer.Bounds.Width, layer.Bounds.Height));
				}
			}
			PunchHidden(stillCache, -origin.X, -origin.Y);
		}

		static void Blit(Graphics g, Image image, Rectangle dest)
		{
			if (image == null || dest.Width < 1 || dest.Height < 1 || image.Width < 1 || image.Height < 1)
				return;
			g.InterpolationMode = InterpolationMode.NearestNeighbor;
			g.PixelOffsetMode = PixelOffsetMode.None;
			g.DrawImage(image, dest, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel);
		}

		List<ChunkLayer> movedLayers = new List<ChunkLayer>();
		List<Rectangle> movedStarts = new List<Rectangle>();
		byte[] movedPixels;

		void BeginContentMove(Point raw)
		{
			movedLayers.Clear();
			movedStarts.Clear();
			for (int i = 0; i < layers.Count; i++)
			{
				if (!layers[i].Visible || !layers[i].Bounds.IntersectsWith(selection))
					continue;
				movedLayers.Add(layers[i]);
				movedStarts.Add(layers[i].Bounds);
			}
			movedPixels = new byte[Math.Max(1, selection.Width * selection.Height)];
			Bitmap cut = new Bitmap(Math.Max(1, selection.Width), Math.Max(1, selection.Height), PixelFormat.Format32bppArgb);
			for (int y = 0; y < selection.Height; y++)
				for (int x = 0; x < selection.Width; x++)
				{
					int sx = selection.X + x;
					int sy = selection.Y + y;
					byte index = 0;
					if (sx >= 0 && sy >= 0 && sx < tile.Width && sy < tile.Height)
					{
						index = tile[sx, sy];
						tile[sx, sy] = 0;
						if (hidden != null)
							hidden[sy * tile.Width + sx] = false;
					}
					movedPixels[y * selection.Width + x] = index;
					if (index != 0)
						cut.SetPixel(x, y, LevelData.PaletteToColor(index / 16, index % 16, false));
				}
			if (selectionImage != null)
				selectionImage.Dispose();
			selectionImage = cut;
			selectionFloating = true;
			movingSelection = true;
			moveAnchor = raw;
			moveOrigin = selection.Location;
			DrawTile();
		}

		void UpdateContentMove(Point raw)
		{
			Point delta = new Point(raw.X - moveAnchor.X, raw.Y - moveAnchor.Y);
			Point next = new Point(moveOrigin.X + delta.X, moveOrigin.Y + delta.Y);
			if (next == selection.Location)
				return;
			selection.Location = next;
			for (int i = 0; i < movedLayers.Count; i++)
			{
				Rectangle bounds = movedStarts[i];
				bounds.Offset(delta);
				movedLayers[i].Bounds = bounds;
			}
			DrawMove();
		}

		void FinishContentMove()
		{
			bool ink = false;
			if (movedPixels != null)
				for (int i = 0; i < movedPixels.Length; i++)
					if (movedPixels[i] != 0)
						ink = true;
			if (ink && selectionImage != null && selection.Width > 0 && selection.Height > 0)
			{
				Bitmap image = selectionImage;
				selectionImage = null;
				layerSerial++;
				layers.Add(new ChunkLayer
				{
					Name = "Seleção " + layerSerial,
					Image = image,
					Bounds = selection
				});
				activeLayer = layers.Count - 1;
				RefreshLayerList();
			}
			else if (selectionImage != null)
			{
				selectionImage.Dispose();
				selectionImage = null;
			}
			movedPixels = null;
			movedLayers.Clear();
			movedStarts.Clear();
			selectionFloating = false;
		}

		static void FillChecker(Graphics g, Rectangle area)
		{
			using (SolidBrush dark = new SolidBrush(Color.FromArgb(120, 120, 120)))
			using (SolidBrush light = new SolidBrush(Color.FromArgb(168, 168, 168)))
			{
				for (int y = area.Top; y < area.Bottom; y += 8)
					for (int x = area.Left; x < area.Right; x += 8)
						g.FillRectangle(((x / 8 + y / 8) & 1) == 0 ? dark : light, x, y, 8, 8);
			}
		}

		void PunchHidden(Bitmap preview, int ox, int oy)
		{
			if (hidden == null)
				return;
			System.Drawing.Imaging.BitmapData data = preview.LockBits(new Rectangle(0, 0, preview.Width, preview.Height), System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			int stride = data.Stride;
			int absStride = Math.Abs(stride);
			byte[] pixels = new byte[absStride * preview.Height];
			System.Runtime.InteropServices.Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
			for (int y = 0; y < tile.Height; y++)
				for (int x = 0; x < tile.Width; x++)
				{
					if (!hidden[y * tile.Width + x])
						continue;
					int row = stride >= 0 ? oy + y : preview.Height - 1 - (oy + y);
					int i = row * absStride + (ox + x) * 4;
					if (i < 0 || i + 3 >= pixels.Length)
						continue;
					byte tone = (byte)((((x / 8) + (y / 8)) & 1) == 0 ? 168 : 120);
					pixels[i] = tone;
					pixels[i + 1] = tone;
					pixels[i + 2] = tone;
					pixels[i + 3] = 255;
				}
			System.Runtime.InteropServices.Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
			preview.UnlockBits(data);
		}

		bool Allows(int x, int y)
		{
			if (selection.Width <= 0 || selection.Height <= 0)
				return true;
			return MaskAt(x, y);
		}

		bool MaskAt(int x, int y)
		{
			if (x < selection.X || y < selection.Y || x >= selection.Right || y >= selection.Bottom)
				return false;
			if (selectionMask == null)
				return true;
			int index = (y - selection.Y) * selection.Width + (x - selection.X);
			return index >= 0 && index < selectionMask.Length && selectionMask[index];
		}

		void MakeFloating(Bitmap image)
		{
			CommitFloating();
			selectionImage = image;
			selectionFloating = true;
			selectionMask = null;
			selection = new Rectangle(0, 0, image.Width, image.Height);
			tool = Tool.Select;
			selectToolStripButton.Checked = true;
			pencilToolStripButton.Checked = false;
			fillToolStripButton.Checked = false;
			if (scaleButton != null)
				scaleButton.Checked = false;
			if (eraserButton != null)
				eraserButton.Checked = false;
			if (dropperButton != null)
				dropperButton.Checked = false;
			if (wandButton != null)
				wandButton.Checked = false;
			DrawTile();
		}

		Bitmap CopyVisibleSelection()
		{
			if (selectionFloating && selectionImage != null)
				return (Bitmap)selectionImage.Clone();
			Bitmap copy = new Bitmap(Math.Max(1, selection.Width), Math.Max(1, selection.Height), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			for (int y = 0; y < selection.Height; y++)
				for (int x = 0; x < selection.Width; x++)
				{
					if (selectionMask != null && !selectionMask[y * selection.Width + x])
						continue;
					copy.SetPixel(x, y, Sample(selection.X + x, selection.Y + y));
				}
			return copy;
		}

		void LiftSelection(bool clear)
		{
			if (selectionFloating || selection.Width < 1 || selection.Height < 1)
				return;
			selectionImage = CopyVisibleSelection();
			selectionFloating = true;
			if (!clear)
				return;
			for (int y = selection.Y; y < selection.Bottom; y++)
				for (int x = selection.X; x < selection.Right; x++)
				{
					if (!MaskAt(x, y))
						continue;
					bool saved = selectionFloating;
					selectionFloating = false;
					EraseTop(x, y);
					selectionFloating = saved;
				}
		}

		void CommitFloating()
		{
			if (!selectionFloating || selectionImage == null)
				return;
			Bitmap image = selectionImage;
			Rectangle bounds = selection;
			selectionImage = null;
			selectionFloating = false;
			selectionMask = null;
			selection = Rectangle.Empty;
			if (bounds.Width < 1 || bounds.Height < 1)
			{
				image.Dispose();
				return;
			}
			layerSerial++;
			layers.Add(new ChunkLayer
			{
				Name = "Seleção " + layerSerial,
				Image = image,
				Bounds = bounds
			});
			activeLayer = layers.Count - 1;
			RefreshLayerList();
		}

		void MagicWand(Point start)
		{
			if (start.X < 0 || start.Y < 0 || start.X >= tile.Width || start.Y >= tile.Height)
				return;
			byte target = NearestPalette(Sample(start.X, start.Y));
			bool[] seen = new bool[tile.Width * tile.Height];
			bool[] mark = new bool[tile.Width * tile.Height];
			Queue<Point> queue = new Queue<Point>();
			queue.Enqueue(start);
			int minX = start.X;
			int maxX = start.X;
			int minY = start.Y;
			int maxY = start.Y;
			int count = 0;
			while (queue.Count > 0)
			{
				Point point = queue.Dequeue();
				if (point.X < 0 || point.Y < 0 || point.X >= tile.Width || point.Y >= tile.Height)
					continue;
				int index = point.Y * tile.Width + point.X;
				if (seen[index])
					continue;
				seen[index] = true;
				Color color = Sample(point.X, point.Y);
				if (color.A < 16 || NearestPalette(color) != target)
					continue;
				mark[index] = true;
				count++;
				if (point.X < minX) minX = point.X;
				if (point.X > maxX) maxX = point.X;
				if (point.Y < minY) minY = point.Y;
				if (point.Y > maxY) maxY = point.Y;
				queue.Enqueue(new Point(point.X + 1, point.Y));
				queue.Enqueue(new Point(point.X - 1, point.Y));
				queue.Enqueue(new Point(point.X, point.Y + 1));
				queue.Enqueue(new Point(point.X, point.Y - 1));
			}
			if (count == 0)
				return;
			selection = new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
			selectionMask = new bool[selection.Width * selection.Height];
			for (int y = minY; y <= maxY; y++)
				for (int x = minX; x <= maxX; x++)
					if (mark[y * tile.Width + x])
						selectionMask[(y - minY) * selection.Width + (x - minX)] = true;
			selectionFloating = false;
		}

		void DisposeChunkResources()
		{
			if (selectionImage != null)
			{
				selectionImage.Dispose();
				selectionImage = null;
			}
			if (stillCache != null)
			{
				stillCache.Dispose();
				stillCache = null;
			}
			foreach (ChunkLayer layer in layers)
				if (layer.Image != null)
					layer.Image.Dispose();
			layers.Clear();
			if (paint != null)
			{
				paint.Dispose();
				paint = null;
			}
		}
	}
}

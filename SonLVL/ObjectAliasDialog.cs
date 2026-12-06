using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SonicRetro.SonLVL.GUI
{
	public class ObjectAliasDialog : Form
	{
		const int MaxSide = 512;
		const int MaxOffset = 16384;
		readonly TextBox nameBox;
		readonly PictureBox preview;
		readonly Button clearButton;
		readonly NumericUpDown widthBox;
		readonly NumericUpDown heightBox;
		readonly NumericUpDown offsetXBox;
		readonly NumericUpDown offsetYBox;
		readonly Label sizeInfo;
		Bitmap chosen;
		int baselineW;
		int baselineH;
		int baselineX;
		int baselineY;

		public string ObjectName { get { return nameBox.Text.Trim(); } }
		public Bitmap ChosenImage { get { return chosen; } }
		public int TargetWidth { get { return (int)widthBox.Value; } }
		public int TargetHeight { get { return (int)heightBox.Value; } }
		public int OffsetX { get { return (int)offsetXBox.Value; } }
		public int OffsetY { get { return (int)offsetYBox.Value; } }
		public bool ImageChanged { get; private set; }
		public bool ClearImage { get; private set; }
		public event EventHandler LivePreview;
		bool live;

		public ObjectAliasDialog(byte id, string currentName, Image currentImage, int offsetX, int offsetY, string title = null)
		{
			Text = title ?? ("Nome e miniatura — objeto $" + id.ToString("X2"));
			FormBorderStyle = FormBorderStyle.FixedDialog;
			StartPosition = FormStartPosition.CenterParent;
			MinimizeBox = false;
			MaximizeBox = false;
			ClientSize = new Size(460, 430);
			Font = SystemFonts.MessageBoxFont;

			Label help = new Label();
			help.SetBounds(12, 8, 436, 52);
			help.Text = "O tamanho é em pixels do mapa, até 512. A posição move o desenho em volta do ponto do objeto: Y negativo sobe. Para a esteira ficar no chão, use No chão.";

			Label nameLabel = new Label();
			nameLabel.SetBounds(12, 64, 40, 20);
			nameLabel.Text = "Nome";

			nameBox = new TextBox();
			nameBox.SetBounds(56, 61, 392, 22);
			nameBox.Text = currentName ?? "";

			Label picLabel = new Label();
			picLabel.SetBounds(12, 96, 80, 20);
			picLabel.Text = "Miniatura";

			preview = new PictureBox();
			preview.SetBounds(12, 118, 96, 96);
			preview.BorderStyle = BorderStyle.FixedSingle;
			preview.SizeMode = PictureBoxSizeMode.CenterImage;
			preview.BackColor = Color.Black;

			Button browse = new Button();
			browse.SetBounds(120, 118, 150, 26);
			browse.Text = "Escolher imagem...";
			browse.Click += Browse_Click;

			clearButton = new Button();
			clearButton.SetBounds(280, 118, 150, 26);
			clearButton.Text = "Tirar miniatura";
			clearButton.Click += Clear_Click;

			Label sizeLabel = new Label();
			sizeLabel.SetBounds(120, 156, 70, 20);
			sizeLabel.Text = "Tamanho";

			widthBox = new NumericUpDown();
			widthBox.SetBounds(190, 154, 70, 22);
			widthBox.Minimum = 1;
			widthBox.Maximum = MaxSide;
			widthBox.Value = 16;
			widthBox.Enabled = false;
			widthBox.ValueChanged += Size_Changed;

			Label xLabel = new Label();
			xLabel.SetBounds(264, 156, 16, 20);
			xLabel.Text = "×";

			heightBox = new NumericUpDown();
			heightBox.SetBounds(282, 154, 70, 22);
			heightBox.Minimum = 1;
			heightBox.Maximum = MaxSide;
			heightBox.Value = 16;
			heightBox.Enabled = false;
			heightBox.ValueChanged += Size_Changed;

			Label pxLabel = new Label();
			pxLabel.SetBounds(356, 156, 50, 20);
			pxLabel.Text = "pixels";

			sizeInfo = new Label();
			sizeInfo.SetBounds(120, 180, 328, 32);
			sizeInfo.Text = "Escolha uma imagem para definir o tamanho.";

			Label posLabel = new Label();
			posLabel.SetBounds(12, 230, 436, 20);
			posLabel.Text = "Posição do desenho em relação ao ponto do objeto";

			Label oxLabel = new Label();
			oxLabel.SetBounds(12, 256, 20, 20);
			oxLabel.Text = "X";

			offsetXBox = new NumericUpDown();
			offsetXBox.SetBounds(32, 254, 80, 22);
			offsetXBox.Minimum = -MaxOffset;
			offsetXBox.Maximum = MaxOffset;
			offsetXBox.Enabled = false;
			offsetXBox.ValueChanged += Size_Changed;

			Label oyLabel = new Label();
			oyLabel.SetBounds(124, 256, 20, 20);
			oyLabel.Text = "Y";

			offsetYBox = new NumericUpDown();
			offsetYBox.SetBounds(144, 254, 80, 22);
			offsetYBox.Minimum = -MaxOffset;
			offsetYBox.Maximum = MaxOffset;
			offsetYBox.Enabled = false;
			offsetYBox.ValueChanged += Size_Changed;

			Button center = new Button();
			center.SetBounds(240, 252, 100, 26);
			center.Text = "Centralizar";
			center.Click += Center_Click;

			Button ground = new Button();
			ground.SetBounds(348, 252, 100, 26);
			ground.Text = "No chão";
			ground.Click += Ground_Click;

			Label posHelp = new Label();
			posHelp.SetBounds(12, 284, 436, 36);
			posHelp.Text = "Centralizar deixa o meio do desenho no ponto. No chão encosta a base do desenho nesse ponto, para a esteira e a plataforma ficarem no piso.";

			if (currentImage != null)
			{
				chosen = new Bitmap(currentImage);
				int w = Math.Max(1, Math.Min(MaxSide, chosen.Width));
				int h = Math.Max(1, Math.Min(MaxSide, chosen.Height));
				baselineW = w;
				baselineH = h;
				baselineX = offsetX;
				baselineY = offsetY;
				widthBox.Value = w;
				heightBox.Value = h;
				offsetXBox.Value = Math.Max(-MaxSide, Math.Min(MaxSide, offsetX));
				offsetYBox.Value = Math.Max(-MaxSide, Math.Min(MaxSide, offsetY));
				widthBox.Enabled = true;
				heightBox.Enabled = true;
				offsetXBox.Enabled = true;
				offsetYBox.Enabled = true;
				UpdateSizeInfo();
			}

			Button ok = new Button();
			ok.SetBounds(268, 392, 84, 26);
			ok.Text = "OK";
			ok.Click += Ok_Click;

			Button cancel = new Button();
			cancel.SetBounds(360, 392, 84, 26);
			cancel.Text = "Cancelar";
			cancel.DialogResult = DialogResult.Cancel;

			AcceptButton = ok;
			CancelButton = cancel;
			Controls.AddRange(new Control[] {
				help, nameLabel, nameBox, picLabel, preview, browse, clearButton,
				sizeLabel, widthBox, xLabel, heightBox, pxLabel, sizeInfo,
				posLabel, oxLabel, offsetXBox, oyLabel, offsetYBox, center, ground, posHelp,
				ok, cancel
			});
			live = true;
		}

		void Ok_Click(object sender, EventArgs e)
		{
			if (nameBox.Text.Trim().Length == 0)
			{
				MessageBox.Show(this, "Escreva um nome para o objeto.", "SonLVL", MessageBoxButtons.OK, MessageBoxIcon.Information);
				nameBox.Focus();
				return;
			}
			if (chosen != null && (TargetWidth != baselineW || TargetHeight != baselineH))
				ImageChanged = true;
			DialogResult = DialogResult.OK;
		}

		void Size_Changed(object sender, EventArgs e)
		{
			UpdateSizeInfo();
			RaiseLive();
		}

		void Center_Click(object sender, EventArgs e)
		{
			if (chosen == null) return;
			SetOffset(-TargetWidth / 2, -TargetHeight / 2);
		}

		void Ground_Click(object sender, EventArgs e)
		{
			if (chosen == null) return;
			SetOffset(-TargetWidth / 2, -TargetHeight);
		}

		void SetOffset(int x, int y)
		{
			offsetXBox.Value = Math.Max(offsetXBox.Minimum, Math.Min(offsetXBox.Maximum, x));
			offsetYBox.Value = Math.Max(offsetYBox.Minimum, Math.Min(offsetYBox.Maximum, y));
			RaiseLive();
		}

		void RaiseLive()
		{
			if (live)
				LivePreview?.Invoke(this, EventArgs.Empty);
		}

		void UpdateSizeInfo()
		{
			if (chosen == null)
			{
				sizeInfo.Text = "Escolha uma imagem para definir o tamanho.";
				if (preview.Image != null) { preview.Image.Dispose(); preview.Image = null; }
				return;
			}
			int w = (int)widthBox.Value;
			int h = (int)heightBox.Value;
			sizeInfo.Text = "Arquivo: " + chosen.Width + "×" + chosen.Height + " px. No mapa: " + w + "×" + h + " px.";
			Bitmap fitted = new Bitmap(96, 96, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			using (Graphics g = Graphics.FromImage(fitted))
			{
				g.Clear(Color.Black);
				g.InterpolationMode = InterpolationMode.NearestNeighbor;
				g.PixelOffsetMode = PixelOffsetMode.Half;
				double scale = Math.Min(96.0 / w, 96.0 / h);
				int dw = Math.Max(1, (int)Math.Round(w * scale));
				int dh = Math.Max(1, (int)Math.Round(h * scale));
				g.DrawImage(chosen, (96 - dw) / 2, (96 - dh) / 2, dw, dh);
			}
			Image old = preview.Image;
			preview.Image = fitted;
			if (old != null) old.Dispose();
		}

		static void Fit(int sw, int sh, out int w, out int h)
		{
			int side = Math.Max(sw, sh);
			double scale = side > MaxSide ? (double)MaxSide / side : 1;
			w = Math.Max(1, Math.Min(MaxSide, (int)Math.Round(sw * scale)));
			h = Math.Max(1, Math.Min(MaxSide, (int)Math.Round(sh * scale)));
		}

		void Browse_Click(object sender, EventArgs e)
		{
			using (OpenFileDialog dlg = new OpenFileDialog())
			{
				dlg.Title = "Miniatura do objeto";
				dlg.Filter = "Imagens|*.png;*.bmp;*.gif;*.jpg;*.jpeg|Todos os arquivos|*.*";
				if (dlg.ShowDialog(this) != DialogResult.OK) return;
				Bitmap bmp = new Bitmap(dlg.FileName);
				if (chosen != null) chosen.Dispose();
				chosen = bmp;
				ImageChanged = true;
				ClearImage = false;
				int w, h;
				Fit(bmp.Width, bmp.Height, out w, out h);
				widthBox.Enabled = true;
				heightBox.Enabled = true;
				offsetXBox.Enabled = true;
				offsetYBox.Enabled = true;
				widthBox.Value = w;
				heightBox.Value = h;
				SetOffset(-w / 2, -h / 2);
				UpdateSizeInfo();
				RaiseLive();
			}
		}

		void Clear_Click(object sender, EventArgs e)
		{
			if (chosen != null) { chosen.Dispose(); chosen = null; }
			ImageChanged = true;
			ClearImage = true;
			widthBox.Enabled = false;
			heightBox.Enabled = false;
			offsetXBox.Enabled = false;
			offsetYBox.Enabled = false;
			if (preview.Image != null) { preview.Image.Dispose(); preview.Image = null; }
			UpdateSizeInfo();
			RaiseLive();
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing && chosen != null)
			{
				chosen.Dispose();
				chosen = null;
			}
			base.Dispose(disposing);
		}
	}
}

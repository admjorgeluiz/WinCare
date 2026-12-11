using System;
using System.Drawing;
using System.Windows.Forms;
using QRCoder;

namespace OtimizadorWindows
{
    public static class QrHelper
    {
        public static void ShowQrDialog(Form owner, string title, string subtitle, string payload)
        {
            var dlg = new Form
            {
                Text = title,
                Size = new Size(420, 500),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(15, 17, 25),
                ForeColor = Color.FromArgb(242, 245, 252),
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblSub = new Label
            {
                Text = subtitle,
                ForeColor = Color.FromArgb(148, 158, 182),
                Location = new Point(20, 16),
                Size = new Size(364, 40),
                TextAlign = ContentAlignment.MiddleCenter
            };

            Bitmap qrBmp = null;
            try
            {
                using (var gen = new QRCodeGenerator())
                using (var data = gen.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M))
                using (var code = new QRCode(data))
                {
                    qrBmp = code.GetGraphic(8, Color.Black, Color.White, true);
                }
            }
            catch { }

            var pic = new PictureBox
            {
                Location = new Point(52, 66),
                Size = new Size(300, 300),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.White,
                Image = qrBmp
            };

            var btnCopy = new ModernButton
            {
                Text = "Copiar JSON",
                Glyph = "\uE8C8",
                FillColor = Color.FromArgb(56, 189, 248),
                HoverColor = Color.FromArgb(90, 205, 252),
                PressColor = Color.FromArgb(14, 165, 233),
                Location = new Point(52, 386),
                Size = new Size(146, 38)
            };
            btnCopy.Click += delegate
            {
                try
                {
                    Clipboard.SetText(payload);
                    btnCopy.Text = "Copiado!";
                }
                catch { }
            };

            var btnClose = new ModernButton
            {
                Text = "Fechar",
                FillColor = Color.FromArgb(50, 58, 82),
                HoverColor = Color.FromArgb(66, 76, 106),
                PressColor = Color.FromArgb(38, 44, 64),
                Location = new Point(206, 386),
                Size = new Size(146, 38)
            };
            btnClose.Click += delegate { dlg.Close(); };

            dlg.Controls.Add(lblSub);
            dlg.Controls.Add(pic);
            dlg.Controls.Add(btnCopy);
            dlg.Controls.Add(btnClose);
            dlg.FormClosed += delegate { if (qrBmp != null) qrBmp.Dispose(); };
            dlg.ShowDialog(owner);
        }
    }
}

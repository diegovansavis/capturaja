using System;
using System.Windows.Forms;

namespace CapturaJa
{
    public class BlockUpdateForm : Form
    {
        public BlockUpdateForm(string url)
        {
            Text = "Atualização disponível";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            MaximizeBox = false;
            ClientSize = new System.Drawing.Size(420, 200);
            BackColor = System.Drawing.Color.FromArgb(20,20,20);

            var lbl = new System.Windows.Forms.Label { Text = "Nova versão do CapturaJá disponível.\nAtualize para continuar.", ForeColor = System.Drawing.Color.White, AutoSize = true, Location = new System.Drawing.Point(20, 20), Font = new System.Drawing.Font("Segoe UI", 12) };
            Controls.Add(lbl);

            var btn = new Button { Text = "Atualizar agora", Location = new System.Drawing.Point(20, 100), Size = new System.Drawing.Size(380, 50), FlatStyle = System.Windows.Forms.FlatStyle.Flat, BackColor = System.Drawing.Color.FromArgb(255,215,0), ForeColor = System.Drawing.Color.Black, Font = new System.Drawing.Font("Segoe UI", 12, System.Drawing.FontStyle.Bold) };
            btn.Click += (s, e) =>
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch { }
                Close();
            };
            Controls.Add(btn);
        }
    }
}

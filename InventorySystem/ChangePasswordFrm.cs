using System;
using System.Drawing;
using System.Windows.Forms;
using InventorySystem.Services;

namespace InventorySystem
{
    internal sealed class ChangePasswordFrm : Form
    {
        private readonly TextBox currentBox = new TextBox();
        private readonly TextBox newBox = new TextBox();
        private readonly TextBox confirmBox = new TextBox();

        public ChangePasswordFrm()
        {
            Text = "Change password";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 9F);
            ClientSize = new Size(400, 190);

            AddField("Current password", currentBox, 20);
            AddField("New password", newBox, 68);
            AddField("Confirm new password", confirmBox, 116);

            var save = new AntdUI.Button { Text = "Change", Location = new Point(250, 150), Size = new Size(130, 30) };
            save.Click += Save_Click;
            Controls.Add(save);
        }

        private void AddField(string caption, TextBox box, int top)
        {
            var label = new Label { Text = caption, Location = new Point(20, top), AutoSize = true };
            box.Location = new Point(20, top + 21);
            box.Size = new Size(360, 26);
            box.UseSystemPasswordChar = true;
            Controls.Add(label);
            Controls.Add(box);
        }

        private void Save_Click(object sender, EventArgs e)
        {
            if (newBox.Text.Length == 0 || newBox.Text != confirmBox.Text)
            {
                MessageBox.Show(this, "The new passwords do not match.", "Change password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!RecoveryService.ChangePassword(LoginFrm.CurrentUsername, currentBox.Text, newBox.Text))
            {
                MessageBox.Show(this, "The current password is incorrect.", "Change password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show(this, "Password changed.", "Change password", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}

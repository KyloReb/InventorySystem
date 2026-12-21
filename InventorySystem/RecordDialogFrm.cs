using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using InventorySystem.Services;

namespace InventorySystem
{
    internal sealed class RecordDialogFrm : Form
    {
        private readonly List<Control> inputs = new List<Control>();
        private readonly List<DataColumn> columns = new List<DataColumn>();

        public Dictionary<string, object> Values { get; } = new Dictionary<string, object>();

        public RecordDialogFrm(DataTable schema, string tableType)
        {
            Text = "Add " + tableType + " record";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScroll = true;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9F);

            string addedColumn = AppSettings.AuditDateAddedColumn;
            string editedColumn = AppSettings.AuditLastEditedColumn;
            string remarksColumn = AppSettings.RemarksColumn;
            int top = 22;

            foreach (DataColumn column in schema.Columns)
            {
                if (string.Equals(column.ColumnName, addedColumn, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(column.ColumnName, editedColumn, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(column.ColumnName, remarksColumn, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var label = new Label
                {
                    Text = column.ColumnName,
                    Location = new Point(20, top + 5),
                    AutoSize = true,
                    ForeColor = Color.FromArgb(51, 65, 85)
                };

                bool isLocation = string.Equals(column.ColumnName, AppSettings.LocationColumn, StringComparison.OrdinalIgnoreCase);
                Control input;
                if (column.DataType == typeof(DateTime))
                {
                    input = new DateTimePicker
                    {
                        Format = DateTimePickerFormat.Short,
                        ShowCheckBox = true,
                        Checked = false,
                        Location = new Point(180, top),
                        Size = new Size(420, 26)
                    };
                }
                else
                {
                    var field = new AntdUI.Input
                    {
                        Location = new Point(180, top),
                        Size = isLocation ? new Size(420, 90) : new Size(420, 26),
                        Multiline = isLocation,
                        AutoScroll = isLocation,
                        PlaceholderText = PlaceholderFor(column, ReferenceEquals(column, schema.Columns[0]))
                    };

                    if (IsNumericColumn(column))
                    {
                        field.KeyPress += NumericOnly_KeyPress;
                    }

                    input = field;
                }

                Controls.Add(label);
                Controls.Add(input);
                inputs.Add(input);
                columns.Add(column);
                top += isLocation ? 110 : 38;
            }

            var addButton = new AntdUI.Button
            {
                Text = "Add",
                Location = new Point(205, top + 14),
                Size = new Size(110, 34)
            };
            addButton.Click += (s, e) => Submit();

            var cancelButton = new AntdUI.Button
            {
                Text = "Cancel",
                Location = new Point(325, top + 14),
                Size = new Size(110, 34)
            };
            cancelButton.Click += (s, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            Controls.Add(addButton);
            Controls.Add(cancelButton);
            ClientSize = new Size(640, top + 64);
        }

        private void Submit()
        {
            Values.Clear();

            for (int index = 0; index < inputs.Count; index++)
            {
                DataColumn column = columns[index];
                Control input = inputs[index];
                object value;

                if (input is DateTimePicker picker)
                {
                    value = picker.Checked ? picker.Value : DBNull.Value;
                }
                else
                {
                    string text = input.Text.Trim();
                    if (text.Length == 0)
                    {
                        value = DBNull.Value;
                    }
                    else if (column.DataType == typeof(int))
                    {
                        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
                        {
                            Invalid(column.ColumnName, "a whole number");
                            return;
                        }

                        value = number;
                    }
                    else if (column.DataType == typeof(decimal))
                    {
                        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal number))
                        {
                            Invalid(column.ColumnName, "a decimal number");
                            return;
                        }

                        value = number;
                    }
                    else
                    {
                        value = text;
                    }
                }

                Values[column.ColumnName] = value;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private static string PlaceholderFor(DataColumn column, bool isKey)
        {
            if (isKey)
            {
                return "Auto-generated if blank";
            }

            if (string.Equals(column.ColumnName, AppSettings.QuantityColumn, StringComparison.OrdinalIgnoreCase))
            {
                return "Numbers only";
            }

            if (column.ColumnName.EndsWith("Name", StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            return "Optional";
        }

        private static bool IsNumericColumn(DataColumn column)
        {
            return string.Equals(column.ColumnName, AppSettings.QuantityColumn, StringComparison.OrdinalIgnoreCase);
        }

        private static void NumericOnly_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
            {
                e.Handled = true;
            }
        }

        private void Invalid(string columnName, string expectation)
        {
            MessageBox.Show(this,
                $"'{columnName}' expects {expectation}.",
                "Invalid value",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;

namespace InventorySystem.Services
{
    internal sealed class DashboardService
    {
        public DashboardData Build(DataTable table, string tableType)
        {
            var data = new DashboardData { TableType = tableType };

            if (table == null || table.Rows.Count == 0)
            {
                data.ChartTitle = "No data";
                return data;
            }

            bool isSupplies = string.Equals(tableType, "Supplies", StringComparison.OrdinalIgnoreCase);
            DataColumn locationColumn = FindColumn(table, "Location");
            DataColumn quantityColumn = FindColumn(table, "Quantity");
            DataColumn classificationColumn = FindColumn(table, "Classification");
            DataColumn dateColumn = FindColumn(table, "DateTagged");

            data.Metric1Label = isSupplies ? "Items" : "Assets";
            data.Metric1Value = table.Rows.Count.ToString();

            if (isSupplies)
            {
                data.Metric2Label = "Total qty";
                data.Metric2Value = quantityColumn == null
                    ? "0"
                    : Sum(table, quantityColumn).ToString("N0");

                int threshold = AppSettings.DashboardLowStockThreshold;
                int lowStock = quantityColumn == null
                    ? 0
                    : table.Rows.Cast<DataRow>().Count(row => ToDecimal(row[quantityColumn]) <= threshold);

                data.Metric3Label = $"Low stock (≤{threshold})";
                data.Metric3Value = lowStock.ToString();
                data.Metric4Label = "Locations";
                data.Metric4Value = locationColumn == null ? "0" : DistinctCount(table, locationColumn).ToString();

                if (locationColumn != null && quantityColumn != null)
                {
                    data.ChartTitle = "Quantity by location";
                    data.Chart = Group(table, locationColumn, quantityColumn, true);
                }
            }
            else
            {
                data.Metric2Label = "Classes";
                data.Metric2Value = classificationColumn == null ? "0" : DistinctCount(table, classificationColumn).ToString();

                int taggedThisYear = dateColumn == null
                    ? 0
                    : table.Rows.Cast<DataRow>().Count(row => ToDate(row[dateColumn]).Year == DateTime.Now.Year);

                data.Metric3Label = $"Tagged {DateTime.Now.Year}";
                data.Metric3Value = taggedThisYear.ToString();
                data.Metric4Label = "Locations";
                data.Metric4Value = locationColumn == null ? "0" : DistinctCount(table, locationColumn).ToString();

                if (classificationColumn != null)
                {
                    data.ChartTitle = "Assets by classification";
                    data.Chart = Group(table, classificationColumn, null, false);
                }
            }

            if (data.Chart.Count == 0)
            {
                data.ChartTitle = "No chart data";
            }

            return data;
        }

        private static DataColumn FindColumn(DataTable table, params string[] names)
        {
            return table.Columns.Cast<DataColumn>()
                .FirstOrDefault(column => names.Contains(column.ColumnName, StringComparer.OrdinalIgnoreCase));
        }

        private static decimal Sum(DataTable table, DataColumn column)
        {
            return table.Rows.Cast<DataRow>().Sum(row => ToDecimal(row[column]));
        }

        private static int DistinctCount(DataTable table, DataColumn column)
        {
            return table.Rows.Cast<DataRow>()
                .Select(row => Text(row[column]))
                .Where(value => value.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
        }

        private static List<ChartValue> Group(DataTable table, DataColumn labelColumn, DataColumn valueColumn, bool sumValues)
        {
            var groups = table.Rows.Cast<DataRow>()
                .GroupBy(row => Text(row[labelColumn]))
                .Where(group => group.Key.Length > 0);

            if (sumValues && valueColumn != null)
            {
                return groups
                    .Select(group => new ChartValue
                    {
                        Label = Shorten(group.Key),
                        Value = group.Sum(row => ToDecimal(row[valueColumn]))
                    })
                    .OrderByDescending(item => item.Value)
                    .Take(6)
                    .ToList();
            }

            return groups
                .Select(group => new ChartValue { Label = Shorten(group.Key), Value = group.Count() })
                .OrderByDescending(item => item.Value)
                .Take(6)
                .ToList();
        }

        private static string Shorten(string value)
        {
            const int maxLength = 14;
            return value.Length <= maxLength ? value : value.Substring(0, maxLength - 1) + "…";
        }

        private static decimal ToDecimal(object value)
        {
            return decimal.TryParse(Text(value), out decimal result) ? result : 0;
        }

        private static DateTime ToDate(object value)
        {
            return DateTime.TryParse(Text(value), CultureInfo.CurrentCulture, DateTimeStyles.None, out DateTime result)
                ? result
                : DateTime.MinValue;
        }

        private static string Text(object value)
        {
            return value == null || value == DBNull.Value ? string.Empty : value.ToString().Trim();
        }
    }

    internal sealed class DashboardData
    {
        public string TableType { get; set; } = string.Empty;
        public string Metric1Label { get; set; } = string.Empty;
        public string Metric1Value { get; set; } = "0";
        public string Metric2Label { get; set; } = string.Empty;
        public string Metric2Value { get; set; } = "0";
        public string Metric3Label { get; set; } = string.Empty;
        public string Metric3Value { get; set; } = "0";
        public string Metric4Label { get; set; } = string.Empty;
        public string Metric4Value { get; set; } = "0";
        public string ChartTitle { get; set; } = string.Empty;
        public List<ChartValue> Chart { get; set; } = new List<ChartValue>();
    }

    internal sealed class ChartValue
    {
        public string Label { get; set; } = string.Empty;
        public decimal Value { get; set; }
    }
}

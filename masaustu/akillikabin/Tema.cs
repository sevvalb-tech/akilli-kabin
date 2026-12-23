using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace akillikabin
{
    public static class Tema
    {
        public static readonly Color Vurgu = Color.FromArgb(37, 99, 235);   // mavi
        public static readonly Color Koyu = Color.FromArgb(30, 41, 59);    // lacivert
        public static readonly Color Zemin = Color.FromArgb(245, 246, 248); // açık gri
        public static readonly Color Cizgi = Color.FromArgb(226, 232, 240);
        public static readonly Color Gri = Color.FromArgb(148, 163, 184);

        public static void Grid(DataGridView g)
        {
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersDefaultCellStyle.BackColor = Koyu;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Koyu;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 36;
            g.RowTemplate.Height = 30;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.GridColor = Cizgi;
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            g.DefaultCellStyle.SelectionForeColor = Koyu;
        }

     
    }
}
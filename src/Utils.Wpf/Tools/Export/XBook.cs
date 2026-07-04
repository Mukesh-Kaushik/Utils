using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using ClosedXML.Excel;
using ClosedXML.Excel.Drawings;

namespace Utils.Wpf.Tools.Export
{

    public class XBook
    {
        #region member
        string FilePath = string.Empty;

        List<XSheet> sheets;

        #endregion

        #region ctor

        public XBook(string filePath)
        {
            FilePath = filePath;
            sheets = new List<XSheet>();
        }

        #endregion



        public void Add(XSheet sheet)
        {
            sheets.Add( sheet );
        }

        public bool Save(Action<ClosedXML.Excel.XLWorkbook>? postCallback = null)
        {
            if (string.IsNullOrWhiteSpace( FilePath )) return false;

            try
            {
                using (var workbook = new XLWorkbook())
                {
                    foreach (XSheet sheet in sheets)
                    {
                        try
                        {
                            //sheet name can't be longer than 31 characters
                            var sheetName = sheet.Name.Length > 31 ? sheet.Name.Substring( 0, 28 ).Trim() + "..." : sheet.Name;
                            var workSheet = workbook.Worksheets.Add( sheetName );

                            sheet.Save( workSheet );
                            sheet.PostSaveCallback?.Invoke( workSheet );

                            if (sheet.IsProtected)
                            {
                                if (!string.IsNullOrEmpty( sheet.Password ) && !string.IsNullOrWhiteSpace( sheet.Password ))
                                    workSheet.Protection.Protect( sheet.Password );
                                else workSheet.Protection.Protect();
                            }

                        }
                        catch (Exception ex)
                        {
                            Debugger.Break();
                            LogException( ex );
                        }
                    }

                    try
                    {
                        postCallback?.Invoke( workbook );
                    }
                    catch (Exception ex)
                    {
                        LogException( ex );
                    }
                    // Save the workbook
                    workbook.SaveAs( FilePath );
                }

                return true;
            }
            catch (Exception ex)
            {
                LogException( ex );
                return false;
            }
        }

        void LogException(Exception ex)
        {
            Console.WriteLine( ex.Message );
            Console.WriteLine( ex.StackTrace );
            Console.WriteLine( ex.InnerException?.Message );
            Console.WriteLine( ex.InnerException?.StackTrace );
        }
    }

    public abstract class XSheet
    {
        /// <summary>
        /// </summary>


        public string Name { get; protected set; } = null!;
        public bool IsProtected { get; set; }
        public string? Password { get; set; }

        public Action<ClosedXML.Excel.IXLWorksheet>? PostSaveCallback { get; set; }

        public abstract bool Save(ClosedXML.Excel.IXLWorksheet sheet);

        protected void FillIntoCell(ClosedXML.Excel.IXLWorksheet sheet, XCell cell)
        {
            var row = cell.RowIndex;
            var col = cell.ColIndex;
            var span = cell.ColSpan;

            if (cell.IsImage)
            {
                IXLPicture pic = null!;
                if (cell.IsImageFilePathExist)
                {
                    pic = sheet.AddPicture( cell.ImageFilePath! )
                               .MoveTo( row, col );
                }
                else if (cell.ImageBitmapSource != null)
                {
                    using (var stream = new MemoryStream())
                    {
                        var pngBitmapEncoder = new PngBitmapEncoder();
                        pngBitmapEncoder.Frames.Add( BitmapFrame.Create( cell.ImageBitmapSource ) );
                        pngBitmapEncoder.Save( stream );
                        stream.Position = 0;
                        pic = sheet.AddPicture( stream )
                                   .MoveTo( row, col );
                    }
                }
                else if (cell.ImageStream != null)
                {
                    cell.ImageStream.Position = 0;
                    pic = sheet.AddPicture( cell.ImageStream )
                               .MoveTo( row, col );
                }

                if (pic != null)
                {
                    pic.Width = cell.Style.Width;
                    pic.Height = cell.Style.Height;
                    pic.Name = cell.Value?.ToString() ?? $"Image_{row}_{col}";
                }
            }
            else
            {
                string range = span > 1 ? $"{GetColumnLetter( col )}{row}:{GetColumnLetter( col + span - 1 )}{row}" : $"{GetColumnLetter( col )}{row}";

                IXLRange cellsToStyle = sheet.Range( range );

                if (span > 1) cellsToStyle.Merge(); // Merge cells

                cellsToStyle.Style.Alignment.WrapText = cell.Style.Wrap;
                cellsToStyle.Style.Alignment.Horizontal = (XLAlignmentHorizontalValues)cell.Style.HorizontalAlignment; // Cast for compatibility
                cellsToStyle.Style.Alignment.Vertical = (XLAlignmentVerticalValues)cell.Style.VerticalAlignment;   // Cast for compatibility

                // Coloring
                if (cell.Style.BGColor != default)
                {
                    cellsToStyle.Style.Fill.BackgroundColor = XLColor.FromColor( cell.Style.BGColor );
                }

                if (cell.Style.FGColor != default) cellsToStyle.Style.Font.FontColor = XLColor.FromColor( cell.Style.FGColor );
                if (cell.Style.FontSize > 0) cellsToStyle.Style.Font.FontSize = cell.Style.FontSize;


                cellsToStyle.Value = XLCellValue.FromObject( cell.Value );
                if (cell.ValueFrom != null)
                    cellsToStyle.Value = XLCellValue.FromObject( cell.ValueFrom() );

                if (cell.Style.Width == int.MaxValue) sheet.Column( col ).AdjustToContents();
                else if (cell.Style.Width > 0 && sheet.Column( col ).Width != cell.Style.Width) sheet.Column( col ).Width = cell.Style.Width;

                if (cell.Style.Height == int.MaxValue) sheet.Row( row ).AdjustToContents();
                else if (cell.Style.Height > 0 && sheet.Row( row ).Height != cell.Style.Height) sheet.Row( row ).Height = cell.Style.Height;


                if (!string.IsNullOrEmpty( cell.Style.ValueFormat ) && !string.IsNullOrWhiteSpace( cell.Style.ValueFormat ))
                {
                    if (cell.Style.ValueFormat.Any( c => char.IsAsciiLetterLower( c ) || char.IsAsciiLetterUpper( c ) ))
                        cellsToStyle.Style.DateFormat.Format = cell.Style.ValueFormat;
                    else
                        cellsToStyle.Style.NumberFormat.Format = cell.Style.ValueFormat;
                }


                if (cell.Style.BorderStyle != ExcelBorderStyle.None && cell.Style.BorderColor != default)
                {
                    cellsToStyle.Style.Border.OutsideBorder = (XLBorderStyleValues)cell.Style.BorderStyle;
                    cellsToStyle.Style.Border.OutsideBorderColor = XLColor.FromColor( cell.Style.BorderColor );
                }
                else if (cell.Style.BorderStyle != ExcelBorderStyle.None)
                {
                    cellsToStyle.Style.Border.OutsideBorder = (XLBorderStyleValues)cell.Style.BorderStyle;
                }
            }
        }

        protected static string GetColumnLetter(int columnIndex)
        {
            int dividend = columnIndex;
            string columnLetter = string.Empty;
            int modulo;

            while (dividend > 0)
            {
                modulo = (dividend - 1) % 26;
                columnLetter = Convert.ToChar( 65 + modulo ).ToString() + columnLetter;
                dividend = (int)((dividend - modulo) / 26);
            }

            return columnLetter;
        }


        /// <summary>
        /// Version 1 for getting Headers cell.
        /// complex version but it works
        /// </summary>
        /// <param name="columns"></param>
        /// <param name="dataRowStartOffset"></param>
        /// <returns></returns>
        protected static IEnumerable<XCell> GetHeadersFrom(IEnumerable<XColumnBase> columns, out int dataRowStartOffset)
        {
            var subHeadersRowOffset = 0;
            var diffLP = new Dictionary<string, int>();
            var lookup = new Dictionary<string, XCell>();
            var max = -1;
            foreach (XColumnBase _col in columns)
            {
                if (_col.RowIndex == 0) _col.RowIndex = 1;

                var (lvl, rwi) = Find( _col, _col.RowIndex, _col.ColIndex, 1 );

                max = Math.Max( max, lvl );
                diffLP.Add( _col.Identifier, lvl );

                subHeadersRowOffset = Math.Max( _col.SubHeaders.Count, subHeadersRowOffset );
            }

            foreach (XColumnBase _col in columns)
            {
                var lvldiff = max - diffLP[_col.Identifier];
                if (lvldiff > 0)
                {
                    UpdateRowIndex( _col, _col.RowIndex + lvldiff );
                }
            }
            dataRowStartOffset = subHeadersRowOffset;

            return lookup.Values;

            (int, int) Find(XColumnBase? col, int rowIndex, int colIndex, int lvl)
            {
                if (col == null)
                {
                    return (lvl - 1, 0);
                }

                if (!lookup.TryGetValue( col.Identifier, out var xcell ))
                {
                    xcell = new XCell
                    {
                        Value = col.Title,
                        Style = col.Style,
                        ColSpan = col.IsParent ? 0 : 1
                    };
                    lookup.Add( col.Identifier, xcell );
                }

                var _c = lookup[col.Identifier];
                if (col.IsParent)
                {
                    _c.ColSpan++;
                    _c.ColIndex = _c.ColIndex == 0 ? colIndex : Math.Min( _c.ColIndex, colIndex );
                }
                else
                {
                    _c.ColIndex = colIndex;
                }

                var (lv, rwi) = Find( col.Parent, rowIndex, _c.ColIndex, lvl + 1 );
                col.RowIndex = _c.RowIndex = rowIndex + rwi;
                return (lv, rwi + 1);
            }

            void UpdateRowIndex(XColumnBase col, int rwi)
            {
                if (col.Parent != null)
                    UpdateRowIndex( col.Parent, rwi - 1 );

                lookup[col.Identifier].RowIndex = rwi;
                col.RowIndex = rwi;
            }
        }

        /// <summary>
        /// Version 2 for getting Headers cell.
        /// easy version
        /// </summary>
        /// <param name="columns"></param>
        /// <param name="dataRowStartOffset"></param>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException"></exception>
        protected static IEnumerable<XCell> GetHeadersFromV2(IEnumerable<XColumnBase> columns, out int dataRowStartOffset)
        {
            var lookup = new Dictionary<string, XCell>();

            var subHeadersRowOffset = 0;
            var max = -1;
            foreach (XColumnBase _col in columns)
            {
                if (_col.RowIndex == 0) _col.RowIndex = 1;

                var lvl = traverse( _col, 0 );
                max = Math.Max( max, lvl );
                subHeadersRowOffset = Math.Max( _col.SubHeaders.Count, subHeadersRowOffset );
            }

            foreach (XColumnBase _col in columns)
            {
                updateRowIndex( _col, _col.RowIndex + max );
            }
            dataRowStartOffset = subHeadersRowOffset;

            return lookup.Values;

            int traverse(XColumnBase node, int lvl)
            {
                if (node == null || node.Parent == null) return lvl;

                var parent = node.Parent;
                if (parent.ColIndex == 0) parent.ColIndex = node.ColIndex;
                else parent.ColIndex = Math.Min( parent.ColIndex, node.ColIndex );

                parent.ColSpan++;

                return traverse( parent, lvl + 1 );
            }

            void updateRowIndex(XColumnBase? col, int index)
            {
                if (col == null) return;

                if (index == 0) throw new InvalidOperationException( "Index for RowIndex can't be Zero or less than Zero." );

                //------------------XCell----------------------------
                if (!lookup.TryGetValue( col.Identifier, out var cell ))
                {
                    lookup.Add( col.Identifier, cell = new XCell()
                    {
                        Value = col.Title,
                        Style = col.Style,
                        ColSpan = col.ColSpan,
                        ColIndex = col.ColIndex,
                    } );
                }
                cell.RowIndex = index;
                //---------------------------------------------------

                col.RowIndex = index;
                updateRowIndex( col.Parent, index - 1 );
            }
        }
    }

    public class XCellSheet : XSheet
    {

        public XCellSheet(string sheetName)
        {
            this.Name = sheetName;
        }
        public Func<object?, IEnumerable<XCell>> CellPuller { get; set; } = null!;
        public object? CellPullerArgs { get; set; }

        bool Fill(ClosedXML.Excel.IXLWorksheet sheet)
        {
            if (CellPuller is null) return false;

            foreach (XCell cell in CellPuller.Invoke( CellPullerArgs ))
            {
                FillIntoCell( sheet, cell );
            }

            return true;
        }


        public override bool Save(ClosedXML.Excel.IXLWorksheet sheet)
        {
            return Fill( sheet );
        }
    }

    public class XTableSheet<TSrc> : XCellSheet
    {
        public XTableSheet(string sheetName) : base( sheetName ) { }
        public Func<object?, IEnumerable<TSrc>> TableSource { get; set; } = null!;
        public object? TableSourceArgs { get; set; }

        public Func<object?, IEnumerable<XColumn<TSrc>>> ColPuller { get; set; } = null!;
        public object? ColPullerArgs { get; set; }


        bool FillTable(ClosedXML.Excel.IXLWorksheet sheet)
        {
            if (ColPuller is null || TableSource is null) return false;

            

            try
            {
                var cols = ColPuller.Invoke( ColPullerArgs );
                var rowStartOffset = 1;
                var dataRowStartOffset = 0;
                
                // fill header
                foreach (var cell in GetHeadersFrom( cols, out dataRowStartOffset ))
                {
                    FillIntoCell( sheet, cell );

                    if (rowStartOffset < cell.RowIndex) rowStartOffset = cell.RowIndex;
                }

                

                var sources = TableSource.Invoke( TableSourceArgs );

                // now comes the data
                foreach (var col in cols)
                {
                    if (col is null || col.Puller is null) continue;

                    // data row index and col index
                    var rowi = (col.RowIndex < rowStartOffset ? rowStartOffset : col.RowIndex) + 1;
                    var coli = col.ColIndex;

                    // column level value format
                    if (!string.IsNullOrEmpty( col.Style.ValueFormat ) && !string.IsNullOrWhiteSpace( col.Style.ValueFormat ))
                        sheet.Column( coli ).Style.NumberFormat.Format = col.Style.ValueFormat; // Updated property

                    //--------- SUBHEADERS ------------

                    foreach (var cell in col.SubHeaders)
                    {
                        cell.ColIndex = coli;
                        cell.RowIndex = rowi;

                        FillIntoCell( sheet, cell );

                        rowi++;
                    }

                    //------------- DATAROWS -----------------
                    // now overwrite  rowindex for data
                    rowi = (col.RowIndex < rowStartOffset ? rowStartOffset : col.RowIndex) + dataRowStartOffset + 1;

                    int dataIndex = -1;
                    foreach (var item in sources)
                    {
                        dataIndex++;
                        //
                        object value = string.Empty;
                        if (col.Puller != null)
                            value = col.Puller.Invoke( item );

                        // cell value transformer before writing to sheet
                        if (col.CellValueTransFormer != null)
                            value = col.CellValueTransFormer.Invoke( value );

                        sheet.Cell( rowi, coli ).Value = value?.ToString();
                        var cellStyle = col.CellStyle;
                        //---------- CELL STYLE TRNASFORMER per index -------------------------
                        if (col.CellStyleTransFormer != null)
                        {
                            var newStyle = col.CellStyleTransFormer( col, dataIndex, item! );
                            if (newStyle != null) cellStyle = newStyle;
                        }
                        //---------------------------------------------------------------------

                        //wrapping
                        sheet.Cell( rowi, coli ).Style.Alignment.WrapText = cellStyle.Wrap; // Updated access

                        //alignments
                        sheet.Cell( rowi, coli ).Style.Alignment.Horizontal = (XLAlignmentHorizontalValues)cellStyle.HorizontalAlignment; // Cast
                        sheet.Cell( rowi, coli ).Style.Alignment.Vertical = (XLAlignmentVerticalValues)cellStyle.VerticalAlignment;     // Cast

                        //Bg color
                        if (cellStyle.BGColor != default)
                        {
                            sheet.Cell( rowi, coli ).Style.Fill.BackgroundColor = XLColor.FromColor( cellStyle.BGColor ); // Updated access and color conversion
                        }

                        //fontsize and forecolor
                        if (cellStyle.FGColor != default) sheet.Cell( rowi, coli ).Style.Font.FontColor = XLColor.FromColor( cellStyle.FGColor ); // Updated access and color conversion
                        if (cellStyle.FontSize > 0) sheet.Cell( rowi, coli ).Style.Font.FontSize = cellStyle.FontSize;

                        // width
                        if (cellStyle.Width == int.MaxValue) sheet.Column( coli ).AdjustToContents();
                        else if (cellStyle.Width > 0 && sheet.Column( coli ).Width != cellStyle.Width) sheet.Column( coli ).Width = cellStyle.Width;

                        // height
                        if (cellStyle.Height == int.MaxValue) sheet.Row( rowi ).AdjustToContents();
                        else if (cellStyle.Height > 0 && sheet.Row( rowi ).Height != cellStyle.Height) sheet.Row( rowi ).Height = cellStyle.Height;

                        // value format
                        if (!string.IsNullOrEmpty( cellStyle.ValueFormat ) && !string.IsNullOrWhiteSpace( cellStyle.ValueFormat ))
                        {
                            if (cellStyle.ValueFormat.Any( c => char.IsAsciiLetterLower( c ) || char.IsAsciiLetterUpper( c ) ))
                                sheet.Cell( rowi, coli ).Style.DateFormat.Format = cellStyle.ValueFormat;
                            else
                                sheet.Cell( rowi, coli ).Style.NumberFormat.Format = cellStyle.ValueFormat;

                        }
                        //border
                        if (cellStyle.BorderStyle != ExcelBorderStyle.None && cellStyle.BorderColor != default)
                        {
                            sheet.Cell( rowi, coli ).Style.Border.OutsideBorder = (XLBorderStyleValues)cellStyle.BorderStyle; // Updated property
                            sheet.Cell( rowi, coli ).Style.Border.OutsideBorderColor = XLColor.FromColor( cellStyle.BorderColor ); // Updated property and color conversion
                        }
                        else if (cellStyle.BorderStyle != ExcelBorderStyle.None)
                        {
                            sheet.Cell( rowi, coli ).Style.Border.OutsideBorder = (XLBorderStyleValues)cellStyle.BorderStyle; // Updated property
                        }

                        rowi++;
                    }


                    //--------- FOOTERS ------------

                    foreach (var cell in col.Footers)
                    {
                        cell.ColIndex = coli;
                        cell.RowIndex = rowi;

                        FillIntoCell( sheet, cell );

                        rowi++;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine( ex.Message );
                Console.WriteLine( ex.StackTrace );
                Console.WriteLine( ex.InnerException?.Message );
                Console.WriteLine( ex.InnerException?.StackTrace );
                return false;
            }
            finally
            {
                Console.WriteLine( $"===================== Writing End {Name} ==============================" );
            }
        }
        public override bool Save(ClosedXML.Excel.IXLWorksheet sheet)
        {
            return base.Save( sheet ) && FillTable( sheet );
        }
    }


    public class XCell
    {
        /// <summary>
        /// xcolumns level indexing for cell lvl fillup
        /// </summary>
        public int XColCellIndex { get; set; }

        public XCell()
        {
            Style = new CellStyle();
        }

        public static XCell New()
        {
            return new XCell();
        }
        public int ColSpan { get; set; } = 1;
        public int RowIndex { get; set; }
        public int ColIndex { get; set; }

        #region image
        public bool IsImage { get; set; }

        //----- priority order----------------------
        public string? ImageFilePath { get; set; }
        public bool IsImageFilePathExist { get => !string.IsNullOrEmpty( ImageFilePath ) && !string.IsNullOrWhiteSpace( ImageFilePath ) && File.Exists( ImageFilePath ); }

        public BitmapSource? ImageBitmapSource { get; set; }
        public Stream? ImageStream { get; set; }

        //-------------------------------------------

        // --NOTE: fill table first then add picture by offset.
        // --Else changing size of col and row height will impact the visual appearance of picture.
        // FOR dimension set the height and width accordingly
        // FOR name just pass it to Value property

        #endregion

        public CellStyle Style { get; set; }

        //---------------[Either a direct value or a func which return value]--[Func will be priority]---------------------
        public object? Value { get; set; }
        public Func<object>? ValueFrom { get; set; }
        //--------------------------------------

        public static System.Drawing.Color ConvertFromHex(string rgbaHex)
        {
            return ColorTranslator.FromHtml( rgbaHex );
        }

        public void Reset()
        {
            ColSpan = 1;
            Value = string.Empty;
            Style.Reset();
            // for image
            IsImage = false;
            ImageStream = null;
            ImageFilePath = null;
            ImageBitmapSource = null;
        }
    }

    public class XColumn<TSource> : XColumnBase
    {
        public Func<TSource, object> Puller { get; set; } = null!;

        public XColumn(bool isParent = false)
        {
            ColSpan = 1;
            IsParent = isParent;
        }
    }

    /// <summary>
    /// Define either a regular column or header type column
    /// Identifier is must
    /// </summary>
    public class XColumnBase
    {
        /// <summary>
        /// Unique Identifier
        /// </summary>
        public string Identifier { get; set; }

        public XColumnBase()
        {
            Identifier = DateTime.Now.Ticks.ToString();
            Style = new CellStyle();
            CellStyle = new CellStyle();
            SubHeaders = new List<XCell>();
            Footers = new List<XCell>();
        }

        public XColumnBase(bool isParent) : this()
        {
            IsParent = isParent;
            Parent = null;
        }

        public int ColSpan { get; set; }
        public int RowIndex { get; set; }
        public int ColIndex { get; set; }
        public string Title { get; set; } = null!;

        public Func<object, object>? CellValueTransFormer { get; set; }

        /// <summary>
        /// Apply CellStyle for particular cell
        /// Parameter: Current Column, index of current Cell, current Object in SourceArray
        /// Return: CellStyle for cell
        /// </summary>
        public virtual Func<XColumnBase, int, object, CellStyle> CellStyleTransFormer { get; set; } = null!;

        public bool IsParent { get; protected set; } = true;
        public XColumnBase? Parent { get; set; }


        public CellStyle Style { get; set; }
        public CellStyle CellStyle { get; set; }


        /// <summary>
        /// subheader => each cell represent a row b/w column header and datarows
        /// cellData [colspan, rowindex] property will not work here
        /// </summary>
        public List<XCell> SubHeaders { get; set; }

        /// <summary>
        /// Footer => each cell represent a row appended after datarows
        /// cellData [colspan, rowindex] property will not work here
        /// </summary>
        public List<XCell> Footers { get; set; }


        public override int GetHashCode()
        {
            return HashCode.Combine( Identifier.GetHashCode(), RowIndex, ColIndex );
        }

        public override bool Equals(object? obj)
        {
            if (obj is XColumnBase other)
            {
                return other.Identifier.Equals( Identifier ) && other.RowIndex == RowIndex && other.ColIndex == ColIndex;
            }
            return false;
        }
    }


    public class CellStyle
    {
        public string ValueFormat { get; set; } = string.Empty;
        public float FontSize { get; set; }
        public bool Wrap { get; set; }


        public int Width { get; set; }
        public int Height { get; set; }

        public void AutoHeight()
        {
            Height = int.MaxValue;
            Wrap = true;
        }
        public void AutoWidth()
        {
            Width = int.MaxValue;
        }

        // by default Border -> none
        public ExcelBorderStyle BorderStyle { get; set; } = ExcelBorderStyle.None;
        public System.Drawing.Color BorderColor { get; set; }


        // These properties need to change type to ClosedXML's enums
        public XLAlignmentHorizontalValues HorizontalAlignment { get; set; } = XLAlignmentHorizontalValues.General;
        public XLAlignmentVerticalValues VerticalAlignment { get; set; } = XLAlignmentVerticalValues.Justify;


        public System.Drawing.Color BGColor { get; set; }
        public System.Drawing.Color FGColor { get; set; }

        public void Reset()
        {
            Wrap = false;
            BGColor = FGColor = default;
            Height = 0;
            Width = 0;
            FontSize = 0;
            HorizontalAlignment = XLAlignmentHorizontalValues.General; // Updated enum
            VerticalAlignment = XLAlignmentVerticalValues.Justify;     // Updated enum
            ValueFormat = string.Empty;
            BorderColor = default;
            BorderStyle = ExcelBorderStyle.None;
        }

        public CellStyle Clone()
        {
            return new CellStyle
            {
                BGColor = this.BGColor,
                FGColor = this.FGColor,

                HorizontalAlignment = this.HorizontalAlignment,
                VerticalAlignment = this.VerticalAlignment,

                BorderStyle = this.BorderStyle,
                BorderColor = this.BorderColor,

                Height = this.Height,
                Width = this.Width,

                FontSize = this.FontSize,
                ValueFormat = this.ValueFormat,
                Wrap = this.Wrap
            };
        }

        public void CopyFrom(CellStyle style)
        {
            this.BGColor = style.BGColor;
            this.FGColor = style.FGColor;

            this.HorizontalAlignment = style.HorizontalAlignment;
            this.VerticalAlignment = style.VerticalAlignment;

            this.Wrap = style.Wrap;
            this.FontSize = style.FontSize;
            this.ValueFormat = style.ValueFormat;

            this.Height = style.Height;
            this.Width = style.Width;

            this.BorderColor = style.BorderColor;
            this.BorderStyle = style.BorderStyle;
        }
    }

    public enum ExcelBorderStyle
    {
        DashDot,
        DashDotDot,
        Dashed,
        Dotted,
        Double,
        Hair,
        Medium,
        MediumDashDot,
        MediumDashDotDot,
        MediumDashed,
        None,
        SlantDashDot,
        Thick,
        Thin
    }
}

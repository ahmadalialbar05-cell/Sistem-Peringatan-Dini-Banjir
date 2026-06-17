// ============================================================
// FILE: ExportService.cs
// Service Export Data Simulasi ke .xlsx (Excel) dan .jpg
// NuGet: ClosedXML (untuk .xlsx) | SkiaSharp (untuk .jpg screenshot)
// ============================================================

using ClosedXML.Excel;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MauiApp1
{
    public class ExportService
    {
        private static ExportService? _instance;
        public static ExportService Instance
        {
            get { _instance ??= new ExportService(); return _instance; }
        }

        private ExportService() { }

        // -------------------------------------------------------
        // BAGIAN 1: EXPORT KE EXCEL (.xlsx) menggunakan ClosedXML
        // -------------------------------------------------------

        /// <summary>
        /// Export semua log simulasi dari database ke file .xlsx
        /// Kembalikan path file yang berhasil dibuat
        /// </summary>
        public async Task<string> ExportToExcelAsync(
            List<SimulasiLog> logs,
            string namaStasiun = "Stasiun ITS Sukolilo")
        {
            return await Task.Run(() =>
            {
                string fileName = $"SimulasiLog_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
                string folderPath = GetExportFolder();
                string fullPath   = Path.Combine(folderPath, fileName);

                using var workbook  = new XLWorkbook();

                // =============================================
                // SHEET 1: DATA LOG SIMULASI
                // =============================================
                var ws1 = workbook.Worksheets.Add("Log Simulasi");

                // Header styling
                ws1.Range("A1:K1").Style
                   .Font.SetBold(true)
                   .Font.SetFontColor(XLColor.White)
                   .Fill.SetBackgroundColor(XLColor.FromHtml("#1E3A8A"))
                   .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

                string[] headers = {
                    "No", "Timestamp", "Username", "Lokasi",
                    "Air (m)", "Laju (cm/j)",
                    "Fuzzy Centroid", "Fuzzy Status",
                    "ANN Prob (%)", "ANN Status",
                    "Status Akhir"
                };
                for (int col = 0; col < headers.Length; col++)
                    ws1.Cell(1, col + 1).Value = headers[col];

                // Isi data
                for (int row = 0; row < logs.Count; row++)
                {
                    var log = logs[row];
                    int r   = row + 2;

                    ws1.Cell(r, 1).Value  = row + 1;
                    ws1.Cell(r, 2).Value  = log.Timestamp.ToString("dd/MM/yyyy HH:mm:ss");
                    ws1.Cell(r, 3).Value  = log.Username;
                    ws1.Cell(r, 4).Value  = log.NamaLokasi;
                    ws1.Cell(r, 5).Value  = log.KetinggianAir;
                    ws1.Cell(r, 6).Value  = log.LajuKenaikan;
                    ws1.Cell(r, 7).Value  = Math.Round(log.FuzzyCentroid, 2);
                    ws1.Cell(r, 8).Value  = log.FuzzyStatus;
                    ws1.Cell(r, 9).Value  = Math.Round(log.ANNProbabilitas * 100, 2);
                    ws1.Cell(r, 10).Value = log.ANNStatus;
                    ws1.Cell(r, 11).Value = log.StatusAkhir;

                    // Warnai baris berdasarkan status
                    XLColor rowColor;
                    string status = log.FuzzyStatus.ToLower();
                    if      (status.Contains("bahaya") || status.Contains("siaga i"))
                        rowColor = XLColor.FromHtml("#FEE2E2"); // merah muda
                    else if (status.Contains("waspada") || status.Contains("siaga ii"))
                        rowColor = XLColor.FromHtml("#FEF3C7"); // kuning muda
                    else
                        rowColor = XLColor.FromHtml("#D1FAE5"); // hijau muda

                    ws1.Range(r, 1, r, 11).Style.Fill.SetBackgroundColor(rowColor);

                    // Format angka
                    ws1.Cell(r, 5).Style.NumberFormat.Format = "0.00";
                    ws1.Cell(r, 6).Style.NumberFormat.Format = "0.00";
                    ws1.Cell(r, 7).Style.NumberFormat.Format = "0.00";
                    ws1.Cell(r, 9).Style.NumberFormat.Format = "0.00";
                }

                // Border semua sel data
                var dataRange = ws1.Range(1, 1, logs.Count + 1, 11);
                dataRange.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
                dataRange.Style.Border.SetInsideBorder(XLBorderStyleValues.Thin);

                // Auto-fit kolom
                ws1.Columns().AdjustToContents();

                // =============================================
                // SHEET 2: RINGKASAN STATISTIK
                // =============================================
                var ws2 = workbook.Worksheets.Add("Statistik");

                ws2.Cell("A1").Value = "RINGKASAN STATISTIK SIMULASI BANJIR";
                ws2.Cell("A1").Style
                   .Font.SetBold(true)
                   .Font.SetFontSize(14)
                   .Font.SetFontColor(XLColor.FromHtml("#1E3A8A"));
                ws2.Range("A1:D1").Merge();

                ws2.Cell("A2").Value = $"Stasiun  : {namaStasiun}";
                ws2.Cell("A3").Value = $"Diekspor : {DateTime.Now:dd MMMM yyyy, HH:mm}";
                ws2.Cell("A4").Value = $"Total Log: {logs.Count} entri";

                // Tabel ringkasan
                int startRow = 6;
                string[,] stats = {
                    { "Rata-rata Ketinggian Air",  $"{(logs.Count > 0 ? logs.Average(l=>l.KetinggianAir):0):F2} m" },
                    { "Rata-rata Laju Kenaikan",   $"{(logs.Count > 0 ? logs.Average(l=>l.LajuKenaikan):0):F2} cm/j" },
                    { "Rata-rata Fuzzy Centroid",  $"{(logs.Count > 0 ? logs.Average(l=>l.FuzzyCentroid):0):F2}" },
                    { "Rata-rata ANN Probabilitas",$"{(logs.Count > 0 ? logs.Average(l=>l.ANNProbabilitas)*100:0):F2}%" },
                    { "Jumlah Status BAHAYA",      $"{logs.Count(l=>l.FuzzyCentroid >= 65)} entri" },
                    { "Jumlah Status WASPADA",     $"{logs.Count(l=>l.FuzzyCentroid >= 35 && l.FuzzyCentroid < 65)} entri" },
                    { "Jumlah Status AMAN",        $"{logs.Count(l=>l.FuzzyCentroid < 35)} entri" }
                };

                ws2.Cell(startRow, 1).Value = "Metrik";
                ws2.Cell(startRow, 2).Value = "Nilai";
                ws2.Range(startRow, 1, startRow, 2).Style
                   .Font.SetBold(true)
                   .Fill.SetBackgroundColor(XLColor.FromHtml("#1E3A8A"))
                   .Font.SetFontColor(XLColor.White);

                for (int i = 0; i < stats.GetLength(0); i++)
                {
                    ws2.Cell(startRow + 1 + i, 1).Value = stats[i, 0];
                    ws2.Cell(startRow + 1 + i, 2).Value = stats[i, 1];
                }

                ws2.Column(1).AdjustToContents();
                ws2.Column(2).AdjustToContents();
                ws2.Range(startRow, 1, startRow + stats.GetLength(0), 2)
                   .Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin)
                   .Border.SetInsideBorder(XLBorderStyleValues.Thin);

                workbook.SaveAs(fullPath);
                return fullPath;
            });
        }


        // -------------------------------------------------------
        // BAGIAN 2: SIMPAN SCREENSHOT LOG SIMULASI KE .jpg
        // Menggunakan SkiaSharp untuk menggambar hasil di kanvas
        // -------------------------------------------------------

        /// <summary>
        /// Buat gambar JPG berisi ringkasan hasil simulasi terkini
        /// dan simpan ke folder export. Kembalikan path file.
        /// </summary>
        public async Task<string> SaveSimulasiAsJpegAsync(
            SimulasiLog log,
            FuzzyResult fuzzyResult,
            ANNResult   annResult)
        {
            return await Task.Run(() =>
            {
                string fileName  = $"Simulasi_{DateTime.Now:yyyyMMdd_HHmmss}.jpg";
                string folderPath = GetExportFolder();
                string fullPath   = Path.Combine(folderPath, fileName);

                int imgW = 800, imgH = 480;

                using var surface = SKSurface.Create(
                    new SKImageInfo(imgW, imgH, SKColorType.Rgba8888));
                var canvas = surface.Canvas;

                // Latar belakang
                canvas.Clear(SKColor.Parse("#F3F4F6"));

                // --- Header biru ---
                using var paint = new SKPaint();
                paint.Color = SKColor.Parse("#1E3A8A");
                canvas.DrawRect(0, 0, imgW, 70, paint);

                // Judul
                using var fontTitle = new SKFont(SKTypeface.Default, 20);
                paint.Color = SKColors.White;
                canvas.DrawText("SISTEM PERINGATAN DINI BANJIR – HASIL SIMULASI",
                                20, 30, fontTitle, paint);

                using var fontSub = new SKFont(SKTypeface.Default, 13);
                paint.Color = SKColor.Parse("#93C5FD");
                canvas.DrawText(
                    $"Stasiun: {log.NamaLokasi}  |  Dicetak: {DateTime.Now:dd/MM/yyyy HH:mm}",
                    20, 55, fontSub, paint);

                // --- Panel tengah putih ---
                paint.Color = SKColors.White;
                canvas.DrawRoundRect(20, 85, imgW - 40, 310, 10, 10, paint);
                paint.Color = SKColor.Parse("#E5E7EB");
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = 1.5f;
                canvas.DrawRoundRect(20, 85, imgW - 40, 310, 10, 10, paint);
                paint.Style = SKPaintStyle.Fill;

                using var fontLabel = new SKFont(SKTypeface.Default, 12);
                using var fontValue = new SKFont(SKTypeface.Default, 15);

                // Input sensor
                paint.Color = SKColor.Parse("#1F2937");
                canvas.DrawText("INPUT SENSOR:", 40, 115, fontLabel, paint);

                paint.Color = SKColor.Parse("#1E3A8A");
                canvas.DrawText($"Ketinggian Air : {log.KetinggianAir:F2} m",
                                40, 140, fontValue, paint);
                canvas.DrawText($"Laju Kenaikan  : {log.LajuKenaikan:F2} cm/jam",
                                40, 165, fontValue, paint);

                // Divider
                paint.Color = SKColor.Parse("#E5E7EB");
                paint.StrokeWidth = 1;
                paint.Style = SKPaintStyle.Stroke;
                canvas.DrawLine(40, 180, imgW - 40, 180, paint);
                paint.Style = SKPaintStyle.Fill;

                // Hasil Fuzzy FIS
                paint.Color = SKColor.Parse("#1F2937");
                canvas.DrawText("FUZZY FIS (MAMDANI):", 40, 205, fontLabel, paint);

                paint.Color = SKColor.Parse(fuzzyResult.StatusColor);
                canvas.DrawText($"Status : {fuzzyResult.StatusLabel}", 40, 230, fontValue, paint);

                paint.Color = SKColor.Parse("#4B5563");
                canvas.DrawText($"Centroid  : {fuzzyResult.Centroid:F2}",
                                40, 252, fontLabel, paint);
                canvas.DrawText($"Rule aktif: {fuzzyResult.ActiveRuleCount}",
                                300, 252, fontLabel, paint);
                canvas.DrawText(
                    $"μ Air  [R={fuzzyResult.MuAirRendah:F2}, S={fuzzyResult.MuAirSedang:F2}, T={fuzzyResult.MuAirTinggi:F2}]",
                    40, 270, fontLabel, paint);
                canvas.DrawText(
                    $"μ Laju [L={fuzzyResult.MuLajuLambat:F2}, S={fuzzyResult.MuLajuSedang:F2}, C={fuzzyResult.MuLajuCepat:F2}]",
                    40, 288, fontLabel, paint);

                // Divider 2
                paint.Color = SKColor.Parse("#E5E7EB");
                paint.Style = SKPaintStyle.Stroke;
                canvas.DrawLine(40, 302, imgW - 40, 302, paint);
                paint.Style = SKPaintStyle.Fill;

                // Hasil ANN
                paint.Color = SKColor.Parse("#1F2937");
                canvas.DrawText("ANN BACKPROPAGATION:", 40, 322, fontLabel, paint);

                string annColor = annResult.Probability >= 0.75 ? "#DC2626"
                                : annResult.Probability >= 0.45 ? "#D97706"
                                :                                  "#059669";
                paint.Color = SKColor.Parse(annColor);
                canvas.DrawText($"Status : {annResult.StatusLabel}", 40, 347, fontValue, paint);

                paint.Color = SKColor.Parse("#4B5563");
                canvas.DrawText($"Probabilitas : {annResult.ProbPersen:F2}%",
                                40, 368, fontLabel, paint);
                string hiddenStr = string.Join(", ",
                    annResult.HiddenOutput.Select(h => $"{h:F2}"));
                canvas.DrawText($"Hidden  : [{hiddenStr}]",
                                40, 385, fontLabel, paint);

                // --- Footer ---
                paint.Color = SKColor.Parse("#6B7280");
                using var fontFooter = new SKFont(SKTypeface.Default, 11);
                canvas.DrawText(
                    $"ID Log: #{log.Id}  |  User: {log.Username}  |  " +
                    $"Koordinat: {log.Latitude:F4}S, {log.Longitude:F4}E",
                    20, 455, fontFooter, paint);
                canvas.DrawText(
                    "MauiApp1 – Sistem Mitigasi Banjir ITS © 2025",
                    imgW - 300, 455, fontFooter, paint);

                // Encode ke JPG
                using var image  = surface.Snapshot();
                using var data   = image.Encode(SKEncodedImageFormat.Jpeg, 90);
                using var stream = File.OpenWrite(fullPath);
                data.SaveTo(stream);

                return fullPath;
            });
        }


        // -------------------------------------------------------
        // HELPER: Tentukan folder export yang bisa diakses user
        // -------------------------------------------------------
        private string GetExportFolder()
        {
#if ANDROID
            // Android: /sdcard/Download/FloodEWS/
            string baseFolder = Android.OS.Environment.GetExternalStoragePublicDirectory(
                Android.OS.Environment.DirectoryDownloads)!.AbsolutePath;
            string folder = Path.Combine(baseFolder, "FloodEWS");
#elif WINDOWS
            // Windows: Desktop\FloodEWS\
            string baseFolder = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string folder = Path.Combine(baseFolder, "FloodEWS");
#else
            // iOS / macOS / Fallback: App Data Directory
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "FloodEWS");
#endif
            Directory.CreateDirectory(folder);
            return folder;
        }
    }
}

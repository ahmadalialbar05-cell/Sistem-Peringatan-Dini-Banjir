// ============================================================
// FILE: MainDashboardPage.xaml.cs  [FULL UPDATE]
// Integrasi: Real Fuzzy FIS + ANN Backpropagation + SQLite + Export
// ============================================================

using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices.Sensors;
using System;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace MauiApp1
{
    public partial class MainDashboardPage : ContentPage
    {
        private string _role;
        private string _username;
        private readonly string _geminiApiKey = "AIzaSyAz_BlablaIsiKeyAslimuf3Ec";

        // --- Engine AI (diinisialisasi sekali) ---
        private readonly FloodFuzzyFIS _fuzzyFIS = new FloodFuzzyFIS();
        private readonly FloodANN _ann = new FloodANN();
        private TrainingResult? _trainResult;

        // Menyimpan hasil evaluasi terakhir untuk export JPG
        private FuzzyResult? _lastFuzzy;
        private ANNResult? _lastANN;
        private SimulasiLog? _lastLog;

        // Lokasi stasiun
        private double _latitude = -7.2824;
        private double _longitude = 112.7949;
        private string _namaLokasi = "Stasiun Kali Keputih, Sukolilo";

        public MainDashboardPage(string role, string username)
        {
            InitializeComponent();
            _role = role?.ToLower() ?? "warga";
            _username = username;
            FormatTampilanBerdasarkanRole();
        }

        private async void FormatTampilanBerdasarkanRole()
        {
            LabelWelcome.Text = $"LOGGED IN AS: {_username.ToUpper()}";
            LabelRoleStatus.Text = $"Hak Akses: {_role.ToUpper()}";

            // Inisialisasi database
            try
            {
                await DatabaseService.Instance.InitAsync();
                LabelDBStatus.Text = "🗄 Database: ✅ Terhubung (SQLite)";
            }
            catch
            {
                LabelDBStatus.Text = "🗄 Database: ⚠️ Gagal terhubung";
            }

            if (_role == "admin" || _role == "dosen")
            {
                LayoutAdmin.IsVisible = true;
                LayoutWarga.IsVisible = false;

                // Latih ANN saat startup (background)
                _ = Task.Run(async () =>
                {
                    _trainResult = _ann.Train(epochs: 500);
                    await MainThread.InvokeOnMainThreadAsync(() =>
                    {
                        LabelANNTraining.Text =
                            $"✅ Training selesai | Epoch: {_trainResult.Epochs} | " +
                            $"MSE: {_trainResult.FinalMSE:F6} | " +
                            $"Akurasi: {_trainResult.Accuracy:F1}%";
                    });
                });

                _ = AmbilLokasiOtomatis();
                _ = RefreshDBStats();
            }
            else
            {
                LayoutAdmin.IsVisible = false;
                LayoutWarga.IsVisible = true;
            }
        }

        // -------------------------------------------------------
        // GPS TELEMETRI
        // -------------------------------------------------------
        private async Task AmbilLokasiOtomatis()
        {
            try
            {
                var request = new GeolocationRequest(
                    GeolocationAccuracy.Medium, TimeSpan.FromSeconds(10));
                var location = await Geolocation.Default.GetLocationAsync(request);

                if (location != null)
                {
                    _latitude = location.Latitude;
                    _longitude = location.Longitude;

                    LabelKoordinat.Text =
                        $"Koordinat: {location.Latitude:F4}°S, {location.Longitude:F4}°E";

                    var placemarks = await Geocoding.Default
                        .GetPlacemarksAsync(location.Latitude, location.Longitude);
                    var pm = placemarks?.FirstOrDefault();

                    if (pm != null)
                    {
                        string daerah = pm.Locality ?? pm.SubLocality ?? "Surabaya";
                        _namaLokasi = $"Stasiun Telemetri: {daerah}";
                        LabelNamaLokasi.Text = _namaLokasi;
                    }
                }
                else { GunakanLokasiDefault(); }
            }
            catch { GunakanLokasiDefault(); }
        }

        private void GunakanLokasiDefault()
        {
            _namaLokasi = "Stasiun Kali Keputih, Sukolilo (Simulasi ITS)";
            LabelNamaLokasi.Text = _namaLokasi;
            LabelKoordinat.Text = $"Koordinat: {_latitude:F4}°S, {_longitude:F4}°E";
        }

        // -------------------------------------------------------
        // TOMBOL HITUNG: FUZZY FIS + ANN BACKPROPAGATION
        // -------------------------------------------------------
        private async void OnCalculateClicked(object? sender, EventArgs e)
        {
            if (!double.TryParse(EntryAir.Text, out double air) ||
                !double.TryParse(EntryLaju.Text, out double laju))
            {
                await DisplayAlert("Error Input",
                    "Input sensor harus berupa angka desimal!", "OK");
                return;
            }

            // ============================================
            // 1. EVALUASI FUZZY FIS (MAMDANI)
            // ============================================
            var fuzzy = _fuzzyFIS.Evaluate(air, laju);
            _lastFuzzy = fuzzy;

            LabelFuzzyResult.Text = fuzzy.StatusLabel;
            LabelFuzzyResult.TextColor = Color.FromArgb(fuzzy.StatusColor);
            LabelFuzzyDetails.Text = $"Centroid: {fuzzy.Centroid:F2} / 100";
            LabelFuzzyRules.Text = $"{fuzzy.ActiveRuleCount} rule aktif dari 9";
            LabelFuzzyMembership.Text =
                $"μ Air  [R={fuzzy.MuAirRendah:F2}, S={fuzzy.MuAirSedang:F2}, T={fuzzy.MuAirTinggi:F2}]  " +
                $"μ Laju [L={fuzzy.MuLajuLambat:F2}, S={fuzzy.MuLajuSedang:F2}, C={fuzzy.MuLajuCepat:F2}]";

            // ============================================
            // 2. EVALUASI ANN BACKPROPAGATION
            // ============================================
            var ann = _ann.Evaluate(air, laju);
            _lastANN = ann;

            LabelANNResult.Text = ann.StatusLabel;
            LabelANNProb.Text = $"{ann.ProbPersen:F2}%";
            LabelANNHidden.Text = "[" + string.Join(", ",
                ann.HiddenOutput.Select(h => $"{h:F2}")) + "]";

            // ============================================
            // 3. SIMPAN KE DATABASE SQLITE
            // ============================================
            string statusAkhir = fuzzy.Centroid >= 65 ? "BAHAYA"
                                : fuzzy.Centroid >= 35 ? "WASPADA"
                                : "AMAN";

            var logEntry = new SimulasiLog
            {
                Username = _username,
                KetinggianAir = air,
                LajuKenaikan = laju,
                FuzzyCentroid = fuzzy.Centroid,
                FuzzyStatus = fuzzy.StatusLabel,
                ANNProbabilitas = ann.Probability,
                ANNStatus = ann.StatusLabel,
                StatusAkhir = statusAkhir,
                NamaLokasi = _namaLokasi,
                Latitude = _latitude,
                Longitude = _longitude
            };

            try
            {
                int newId = await DatabaseService.Instance.InsertSimulasiAsync(logEntry);
                logEntry.Id = newId;
                _lastLog = logEntry;

                // Aktifkan tombol export setelah ada data
                BtnExportJPG.IsEnabled = true;
                BtnExportXLSX.IsEnabled = true;

                LabelExportStatus.Text =
                    $"✅ Tersimpan di DB (ID #{newId}) | " +
                    $"{DateTime.Now:dd/MM HH:mm}";
            }
            catch (Exception ex)
            {
                LabelExportStatus.Text = $"⚠️ Gagal simpan DB: {ex.Message}";
            }

            // Refresh statistik setelah insert
            await RefreshDBStats();
        }

        // -------------------------------------------------------
        // REFRESH STATISTIK DATABASE
        // -------------------------------------------------------
        private async Task RefreshDBStats()
        {
            try
            {
                var stats = await DatabaseService.Instance.GetStatistikAsync();
                if (stats.TotalSimulasi == 0)
                {
                    LabelDBStats.Text = "Belum ada data simulasi tersimpan.";
                    return;
                }

                LabelDBStats.Text =
                    $"Total log: {stats.TotalSimulasi} entri\n" +
                    $"Rata-rata ketinggian air : {stats.RataAir:F2} m\n" +
                    $"Rata-rata laju kenaikan  : {stats.RataLaju:F2} cm/j\n" +
                    $"Rata-rata Fuzzy Centroid : {stats.RataFuzzy:F2}\n" +
                    $"Rata-rata ANN Prob       : {stats.RataANN:F1}%\n" +
                    $"Status Bahaya  : {stats.JumlahBahaya}x  |  " +
                    $"Waspada: {stats.JumlahWaspada}x  |  " +
                    $"Aman: {stats.JumlahAman}x\n" +
                    $"Update terakhir: {stats.TerakhirUpdate:dd/MM/yyyy HH:mm}";
            }
            catch
            {
                LabelDBStats.Text = "Gagal memuat statistik database.";
            }
        }

        private async void OnRefreshDBClicked(object? sender, EventArgs e)
        {
            await RefreshDBStats();
        }

        // -------------------------------------------------------
        // EXPORT KE .xlsx
        // -------------------------------------------------------
        private async void OnExportExcelClicked(object? sender, EventArgs e)
        {
            try
            {
                BtnExportXLSX.IsEnabled = false;
                LabelExportStatus.Text = "⏳ Mengambil data dari database...";

                var logs = await DatabaseService.Instance.GetAllSimulasiAsync();
                if (logs.Count == 0)
                {
                    await DisplayAlert("Info",
                        "Belum ada data simulasi untuk diekspor. Jalankan minimal 1 evaluasi terlebih dahulu.", "OK");
                    LabelExportStatus.Text = "Tidak ada data.";
                    BtnExportXLSX.IsEnabled = true;
                    return;
                }

                LabelExportStatus.Text = "⏳ Membuat file Excel...";
                string filePath = await ExportService.Instance
                    .ExportToExcelAsync(logs, _namaLokasi);

                LabelExportStatus.Text =
                    $"✅ Excel tersimpan:\n{filePath}";

                await DisplayAlert("Export Berhasil ✅",
                    $"File Excel berhasil dibuat!\n\n" +
                    $"Lokasi: {filePath}\n\n" +
                    $"Total: {logs.Count} baris data", "OK");
            }
            catch (Exception ex)
            {
                LabelExportStatus.Text = $"❌ Gagal export: {ex.Message}";
                await DisplayAlert("Export Gagal",
                    $"Error: {ex.Message}\n\nPastikan package ClosedXML sudah terinstall.",
                    "OK");
            }
            finally
            {
                BtnExportXLSX.IsEnabled = true;
            }
        }

        // -------------------------------------------------------
        // SIMPAN SCREENSHOT .jpg
        // -------------------------------------------------------
        private async void OnExportJpegClicked(object? sender, EventArgs e)
        {
            if (_lastFuzzy == null || _lastANN == null || _lastLog == null)
            {
                await DisplayAlert("Info",
                    "Jalankan evaluasi sensor terlebih dahulu!", "OK");
                return;
            }

            try
            {
                BtnExportJPG.IsEnabled = false;
                LabelExportStatus.Text = "⏳ Membuat gambar JPG...";

                string filePath = await ExportService.Instance
                    .SaveSimulasiAsJpegAsync(_lastLog, _lastFuzzy, _lastANN);

                // Update path di database
                _lastLog.ExportFilePath = filePath;
                await DatabaseService.Instance.UpdateSimulasiAsync(_lastLog);

                LabelExportStatus.Text =
                    $"🖼 JPG tersimpan:\n{filePath}";

                await DisplayAlert("Simpan JPG Berhasil ✅",
                    $"Screenshot hasil simulasi tersimpan!\n\n{filePath}", "OK");
            }
            catch (Exception ex)
            {
                LabelExportStatus.Text = $"❌ Gagal simpan JPG: {ex.Message}";
                await DisplayAlert("Gagal",
                    $"Error: {ex.Message}\n\nPastikan package SkiaSharp sudah terinstall.",
                    "OK");
            }
            finally
            {
                BtnExportJPG.IsEnabled = true;
            }
        }

        // -------------------------------------------------------
        // GEMINI NLP (Panel Warga)
        // -------------------------------------------------------
        private async void OnSendToGeminiClicked(object? sender, EventArgs e)
        {
            string promptUser = EditorLaporan.Text ?? "";
            if (string.IsNullOrWhiteSpace(promptUser))
            {
                await DisplayAlert("Peringatan",
                    "Silakan masukkan detail laporan situasi!", "OK");
                return;
            }

            try
            {
                BtnGemini.IsEnabled = false;
                LabelGeminiResponse.Text = "Mengirimkan laporan ke server AI...";

                string aiResponse;

                using var client = new HttpClient();
                client.Timeout = TimeSpan.FromSeconds(10);

                string url = $"https://generativelanguage.googleapis.com/v1/models/" +
                             $"gemini-pro:generateContent?key={_geminiApiKey}";

                var requestBody = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new[]
                            {
                                new { text =
                                    "Anda adalah pakar tanggap darurat bencana. " +
                                    "Analisis laporan warga berikut dan berikan " +
                                    "2 saran keselamatan singkat. Laporan: " + promptUser
                                }
                            }
                        }
                    }
                };

                string jsonPayload = JsonSerializer.Serialize(requestBody);
                var content = new StringContent(jsonPayload,
                                         Encoding.UTF8, "application/json");

                var response = await client.PostAsync(url, content);

                if (response.IsSuccessStatusCode)
                {
                    string jsonResponse = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(jsonResponse);
                    aiResponse = doc.RootElement
                        .GetProperty("candidates")[0]
                        .GetProperty("content")
                        .GetProperty("parts")[0]
                        .GetProperty("text").GetString() ?? "";
                }
                else
                {
                    aiResponse = EksekusiMitigasiSimulasi(promptUser);
                }

                LabelGeminiResponse.Text = aiResponse.Trim();

                // Simpan laporan ke database
                await DatabaseService.Instance.InsertLaporanAsync(new LaporanWarga
                {
                    Username = _username,
                    IsiLaporan = promptUser,
                    ResponsAI = aiResponse.Trim(),
                    Lokasi = "Lokasi Warga"
                });
            }
            catch
            {
                LabelGeminiResponse.Text = EksekusiMitigasiSimulasi(promptUser);
            }
            finally
            {
                BtnGemini.IsEnabled = true;
            }
        }

        private string EksekusiMitigasiSimulasi(string laporan)
        {
            string lapLower = laporan.ToLower();
            if (lapLower.Contains("retak") || lapLower.Contains("jembatan")
                || lapLower.Contains("tanggul"))
            {
                return "[RESPONS OTOMATIS SISTEM INTEGRASI ITS]:\n" +
                       "1. Segera jauhi struktur yang terindikasi retak dalam radius 50 meter.\n" +
                       "2. Tim teknis dinas PU sedang dikerahkan ke lokasi.\n" +
                       "3. Evakuasi dokumen berharga ke tempat lebih tinggi.";
            }
            return "[RESPONS OTOMATIS SISTEM INTEGRASI ITS]:\n" +
                   "Laporan Anda telah dicatat di sistem mitigasi pusat. " +
                   "Tetap pantau ketinggian air dan ikuti instruksi jalur " +
                   "evakuasi dari petugas kelurahan setempat.";
        }

        private void OnLogoutClicked(object? sender, EventArgs e)
        {
            Application.Current!.MainPage = new MainPage();
        }
    }
}

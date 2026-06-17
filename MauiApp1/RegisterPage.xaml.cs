// ============================================================
// FILE: RegisterPage.xaml.cs  [FIXED - CS8622 Nullability]
// Halaman Registrasi Akun Baru - dengan penyimpanan ke SQLite
// ============================================================

using Microsoft.Maui.Media;
using Microsoft.Maui.Controls;
using System;
using System.IO;
using System.Threading.Tasks;

namespace MauiApp1
{
    public partial class RegisterPage : ContentPage
    {
        private byte[]? _faceData;

        public RegisterPage()
        {
            InitializeComponent();
            SetupRolePicker();
        }

        private void SetupRolePicker()
        {
            PickerRole.Items.Clear();
            PickerRole.Items.Add("Admin (Tim Ahli Geohidrologi)");
            PickerRole.Items.Add("Masyarakat/Warga Terdampak");
        }

        // ✅ FIX CS8622: Tambahkan '?' pada parameter sender dan EventArgs
        private async void OnCaptureFaceClicked(object? sender, EventArgs e)
        {
            try
            {
                var photo = await MediaPicker.Default.CapturePhotoAsync();
                if (photo != null)
                {
                    using var stream = await photo.OpenReadAsync();
                    using var memoryStream = new MemoryStream();
                    await stream.CopyToAsync(memoryStream);
                    _faceData = memoryStream.ToArray();
                    CameraPreview.Source = ImageSource.FromStream(
                        () => new MemoryStream(_faceData));
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error Kamera",
                    $"Tidak dapat mengambil foto: {ex.Message}", "OK");
            }
        }

        // ✅ FIX CS8622: Tambahkan '?' pada parameter sender dan EventArgs
        private async void OnRegisterClicked(object? sender, EventArgs e)
        {
            string user = EntryUsername.Text?.Trim() ?? "";
            string pass = EntryPassword.Text ?? "";

            if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass)
                || PickerRole.SelectedIndex == -1 || _faceData == null)
            {
                await DisplayAlert("Gagal",
                    "Seluruh data registrasi dan foto wajah wajib dipenuhi!", "OK");
                return;
            }

            string selectedRole = PickerRole.SelectedItem?.ToString() ?? "Warga";

            // Simpan ke SQLite Database
            try
            {
                await DatabaseService.Instance.InitAsync();

                // Cek apakah username sudah ada
                var existing = await DatabaseService.Instance
                                     .GetPenggunaByUsernameAsync(user);
                if (existing != null)
                {
                    await DisplayAlert("Gagal",
                        $"Username '{user}' sudah terdaftar! Pilih username lain.", "OK");
                    return;
                }

                // Simpan foto wajah
                string imagePath = Path.Combine(
                    FileSystem.AppDataDirectory, $"{user}_face.png");
                await File.WriteAllBytesAsync(imagePath, _faceData);

                // Insert ke database
                var penggunaBaru = new PenggunaDBO
                {
                    Username = user,
                    PasswordHash = HashHelper.Sha256(pass),
                    Role = selectedRole,
                    FaceImagePath = imagePath
                };
                await DatabaseService.Instance.InsertPenggunaAsync(penggunaBaru);

                // Backup ke Preferences (kompatibilitas kode lama)
                Preferences.Set($"user_pass_{user}", pass);
                Preferences.Set($"user_role_{user}", selectedRole);

                await DisplayAlert("Sukses ✅",
                    $"Akun '{user}' sebagai [{selectedRole}] berhasil didaftarkan!\n" +
                    $"Data tersimpan di database SQLite.", "Masuk");

                Application.Current!.MainPage = new MainPage();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error Database",
                    $"Gagal menyimpan data: {ex.Message}", "OK");
            }
        }

        private void OnBackToLoginClicked(object? sender, EventArgs e)
            => Application.Current!.MainPage = new MainPage();
    }
}

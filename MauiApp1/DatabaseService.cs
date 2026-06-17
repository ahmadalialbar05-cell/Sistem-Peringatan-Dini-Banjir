// ============================================================
// FILE: DatabaseService.cs
// SQLite Database Service untuk Sistem Peringatan Dini Banjir
// NuGet Package: sqlite-net-pcl (Charles Petzold / praeclarum)
// ============================================================

using SQLite;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace MauiApp1
{
    // ============================================================
    // MODEL TABEL DATABASE
    // ============================================================

    /// <summary>Tabel utama log hasil simulasi sensor banjir</summary>
    [Table("SimulasiLog")]
    public class SimulasiLog
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [NotNull]
        public string Username { get; set; } = "";

        [NotNull]
        public DateTime Timestamp { get; set; }

        // Input sensor
        public double KetinggianAir { get; set; }  // meter
        public double LajuKenaikan  { get; set; }  // cm/jam

        // Output Fuzzy FIS
        public double FuzzyCentroid  { get; set; }
        public string FuzzyStatus    { get; set; } = "";

        // Output ANN
        public double ANNProbabilitas { get; set; }  // 0.0 – 1.0
        public string ANNStatus       { get; set; } = "";

        // Status akhir gabungan
        public string StatusAkhir     { get; set; } = "";

        // Lokasi stasiun
        public string NamaLokasi      { get; set; } = "";
        public double Latitude        { get; set; }
        public double Longitude       { get; set; }

        // Path ke file export (opsional)
        public string ExportFilePath  { get; set; } = "";
    }

    /// <summary>Tabel akun pengguna terdaftar</summary>
    [Table("Pengguna")]
    public class PenggunaDBO
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Unique, NotNull]
        public string Username { get; set; } = "";

        [NotNull]
        public string PasswordHash { get; set; } = "";  // simpan hash SHA256

        public string Role         { get; set; } = "Warga";
        public string FaceImagePath{ get; set; } = "";
        public DateTime CreatedAt  { get; set; }
    }

    /// <summary>Tabel laporan pengaduan warga (NLP)</summary>
    [Table("LaporanWarga")]
    public class LaporanWarga
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        public string Username    { get; set; } = "";
        public DateTime Timestamp { get; set; }
        public string IsiLaporan  { get; set; } = "";
        public string ResponsAI   { get; set; } = "";
        public string Lokasi      { get; set; } = "";
    }


    // ============================================================
    // DATABASE SERVICE (Singleton Pattern)
    // ============================================================

    public class DatabaseService
    {
        private static DatabaseService? _instance;
        private static readonly object _lock = new();
        private SQLiteAsyncConnection? _db;
        private bool _isInitialized = false;

        public static DatabaseService Instance
        {
            get
            {
                lock (_lock)
                {
                    _instance ??= new DatabaseService();
                    return _instance;
                }
            }
        }

        private DatabaseService() { }

        // Path file SQLite di penyimpanan internal aplikasi
        private string DbPath =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MauiApp1_FloodDB.db3"
            );

        /// <summary>Inisialisasi koneksi & buat tabel jika belum ada</summary>
        public async Task InitAsync()
        {
            if (_isInitialized) return;

            _db = new SQLiteAsyncConnection(DbPath, SQLiteOpenFlags.ReadWrite
                                                   | SQLiteOpenFlags.Create
                                                   | SQLiteOpenFlags.SharedCache);

            await _db.CreateTableAsync<SimulasiLog>();
            await _db.CreateTableAsync<PenggunaDBO>();
            await _db.CreateTableAsync<LaporanWarga>();

            _isInitialized = true;
        }

        private async Task EnsureReady()
        {
            if (!_isInitialized)
                await InitAsync();
        }


        // -------------------------------------------------------
        // CRUD: SimulasiLog
        // -------------------------------------------------------

        public async Task<int> InsertSimulasiAsync(SimulasiLog log)
        {
            await EnsureReady();
            log.Timestamp = DateTime.Now;
            return await _db!.InsertAsync(log);
        }

        public async Task<List<SimulasiLog>> GetAllSimulasiAsync()
        {
            await EnsureReady();
            return await _db!.Table<SimulasiLog>()
                              .OrderByDescending(x => x.Timestamp)
                              .ToListAsync();
        }

        public async Task<List<SimulasiLog>> GetSimulasiByUserAsync(string username)
        {
            await EnsureReady();
            return await _db!.Table<SimulasiLog>()
                              .Where(x => x.Username == username)
                              .OrderByDescending(x => x.Timestamp)
                              .ToListAsync();
        }

        /// <summary>Ambil N data terbaru</summary>
        public async Task<List<SimulasiLog>> GetRecentSimulasiAsync(int count = 50)
        {
            await EnsureReady();
            return await _db!.Table<SimulasiLog>()
                              .OrderByDescending(x => x.Timestamp)
                              .Take(count)
                              .ToListAsync();
        }

        public async Task<int> UpdateSimulasiAsync(SimulasiLog log)
        {
            await EnsureReady();
            return await _db!.UpdateAsync(log);
        }

        public async Task<int> DeleteSimulasiAsync(int id)
        {
            await EnsureReady();
            return await _db!.DeleteAsync<SimulasiLog>(id);
        }

        public async Task<int> GetTotalSimulasiCountAsync()
        {
            await EnsureReady();
            return await _db!.Table<SimulasiLog>().CountAsync();
        }


        // -------------------------------------------------------
        // CRUD: Pengguna
        // -------------------------------------------------------

        public async Task<int> InsertPenggunaAsync(PenggunaDBO user)
        {
            await EnsureReady();
            user.CreatedAt = DateTime.Now;
            return await _db!.InsertAsync(user);
        }

        public async Task<PenggunaDBO?> GetPenggunaByUsernameAsync(string username)
        {
            await EnsureReady();
            return await _db!.Table<PenggunaDBO>()
                              .Where(u => u.Username == username)
                              .FirstOrDefaultAsync();
        }

        public async Task<bool> ValidasiLoginAsync(string username, string password)
        {
            await EnsureReady();
            string hash = HashHelper.Sha256(password);
            var user = await _db!.Table<PenggunaDBO>()
                                  .Where(u => u.Username == username && u.PasswordHash == hash)
                                  .FirstOrDefaultAsync();
            return user != null;
        }

        // -------------------------------------------------------
        // CRUD: LaporanWarga
        // -------------------------------------------------------

        public async Task<int> InsertLaporanAsync(LaporanWarga laporan)
        {
            await EnsureReady();
            laporan.Timestamp = DateTime.Now;
            return await _db!.InsertAsync(laporan);
        }

        public async Task<List<LaporanWarga>> GetAllLaporanAsync()
        {
            await EnsureReady();
            return await _db!.Table<LaporanWarga>()
                              .OrderByDescending(x => x.Timestamp)
                              .ToListAsync();
        }

        // -------------------------------------------------------
        // Statistik & Ringkasan
        // -------------------------------------------------------

        public async Task<DbStatistik> GetStatistikAsync()
        {
            await EnsureReady();
            var all = await GetAllSimulasiAsync();
            if (all.Count == 0)
                return new DbStatistik();

            return new DbStatistik
            {
                TotalSimulasi   = all.Count,
                RataAir         = all.Average(x => x.KetinggianAir),
                RataLaju        = all.Average(x => x.LajuKenaikan),
                RataFuzzy       = all.Average(x => x.FuzzyCentroid),
                RataANN         = all.Average(x => x.ANNProbabilitas) * 100.0,
                JumlahBahaya    = all.Count(x => x.FuzzyCentroid >= 65),
                JumlahWaspada   = all.Count(x => x.FuzzyCentroid >= 35 && x.FuzzyCentroid < 65),
                JumlahAman      = all.Count(x => x.FuzzyCentroid < 35),
                TerakhirUpdate  = all.First().Timestamp
            };
        }
    }

    public class DbStatistik
    {
        public int      TotalSimulasi  { get; set; }
        public double   RataAir        { get; set; }
        public double   RataLaju       { get; set; }
        public double   RataFuzzy      { get; set; }
        public double   RataANN        { get; set; }
        public int      JumlahBahaya   { get; set; }
        public int      JumlahWaspada  { get; set; }
        public int      JumlahAman     { get; set; }
        public DateTime TerakhirUpdate { get; set; }
    }

    // -------------------------------------------------------
    // Helper: Hash SHA-256 sederhana
    // -------------------------------------------------------
    public static class HashHelper
    {
        public static string Sha256(string input)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(input);
            byte[] hash  = sha.ComputeHash(bytes);
            return BitConverter.ToString(hash).Replace("-", "").ToLower();
        }
    }
}

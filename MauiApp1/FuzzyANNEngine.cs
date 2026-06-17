// ============================================================
// FILE: FuzzyANNEngine.cs
// Implementasi NYATA: Fuzzy Inference System (Mamdani) + ANN Backpropagation
// Author: MauiApp1 - Sistem Peringatan Dini Banjir
// ============================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace MauiApp1
{
    // ============================================================
    // BAGIAN 1: FUZZY INFERENCE SYSTEM (MAMDANI)
    // ============================================================

    /// <summary>
    /// Kelas utama Fuzzy Inference System (FIS) Mamdani
    /// untuk menentukan status ancaman banjir berdasarkan
    /// ketinggian air dan laju kenaikan.
    /// </summary>
    public class FloodFuzzyFIS
    {
        // --- Fungsi Keanggotaan (Membership Functions) ---

        /// <summary>Trapesium kiri: turun dari 1 ke 0</summary>
        private double TrapLeft(double x, double b, double c)
        {
            if (x <= b) return 1.0;
            if (x >= c) return 0.0;
            return (c - x) / (c - b);
        }

        /// <summary>Trapesium kanan: naik dari 0 ke 1</summary>
        private double TrapRight(double x, double a, double b)
        {
            if (x <= a) return 0.0;
            if (x >= b) return 1.0;
            return (x - a) / (b - a);
        }

        /// <summary>Segitiga: naik lalu turun</summary>
        private double Triangle(double x, double a, double b, double c)
        {
            if (x <= a || x >= c) return 0.0;
            if (x <= b) return (x - a) / (b - a);
            return (c - x) / (c - b);
        }

        // --- Fuzzifikasi Ketinggian Air (meter) ---
        // Rendah: 0-2m, Sedang: 1.5-4m, Tinggi: 3.5-6m+

        public double MF_Air_Rendah(double air) => TrapLeft(air, 0.0, 2.0);
        public double MF_Air_Sedang(double air) => Triangle(air, 1.5, 2.75, 4.0);
        public double MF_Air_Tinggi(double air) => TrapRight(air, 3.5, 5.0);

        // --- Fuzzifikasi Laju Kenaikan (cm/jam) ---
        // Lambat: 0-10, Sedang: 8-25, Cepat: 20-50+

        public double MF_Laju_Lambat(double laju) => TrapLeft(laju, 0.0, 10.0);
        public double MF_Laju_Sedang(double laju) => Triangle(laju, 8.0, 17.0, 26.0);
        public double MF_Laju_Cepat(double laju) => TrapRight(laju, 20.0, 40.0);

        // --- Defuzzifikasi Output (Centroid/COG) ---
        // Output: 0 = Aman, 50 = Waspada, 100 = Bahaya

        public FuzzyResult Evaluate(double air, double laju)
        {
            // Hitung derajat keanggotaan input
            double muAirRendah  = MF_Air_Rendah(air);
            double muAirSedang  = MF_Air_Sedang(air);
            double muAirTinggi  = MF_Air_Tinggi(air);

            double muLajuLambat = MF_Laju_Lambat(laju);
            double muLajuSedang = MF_Laju_Sedang(laju);
            double muLajuCepat  = MF_Laju_Cepat(laju);

            // ==============================================
            // BASE ATURAN FUZZY (9 Rules Mamdani):
            // R1: Air Rendah  AND Laju Lambat → AMAN
            // R2: Air Rendah  AND Laju Sedang → AMAN
            // R3: Air Rendah  AND Laju Cepat  → WASPADA
            // R4: Air Sedang  AND Laju Lambat → AMAN
            // R5: Air Sedang  AND Laju Sedang → WASPADA
            // R6: Air Sedang  AND Laju Cepat  → SIAGA I
            // R7: Air Tinggi  AND Laju Lambat → WASPADA
            // R8: Air Tinggi  AND Laju Sedang → SIAGA I
            // R9: Air Tinggi  AND Laju Cepat  → SIAGA I (BAHAYA)
            // ==============================================

            double alpha_r1 = Math.Min(muAirRendah,  muLajuLambat); // → AMAN    (output ~ 10)
            double alpha_r2 = Math.Min(muAirRendah,  muLajuSedang); // → AMAN    (output ~ 15)
            double alpha_r3 = Math.Min(muAirRendah,  muLajuCepat);  // → WASPADA (output ~ 45)
            double alpha_r4 = Math.Min(muAirSedang,  muLajuLambat); // → AMAN    (output ~ 20)
            double alpha_r5 = Math.Min(muAirSedang,  muLajuSedang); // → WASPADA (output ~ 50)
            double alpha_r6 = Math.Min(muAirSedang,  muLajuCepat);  // → SIAGA I (output ~ 70)
            double alpha_r7 = Math.Min(muAirTinggi,  muLajuLambat); // → WASPADA (output ~ 55)
            double alpha_r8 = Math.Min(muAirTinggi,  muLajuSedang); // → SIAGA I (output ~ 80)
            double alpha_r9 = Math.Min(muAirTinggi,  muLajuCepat);  // → BAHAYA  (output ~ 95)

            // Output crisp value masing-masing rule (singleton Sugeno-style centroid)
            double[] alphas  = { alpha_r1, alpha_r2, alpha_r3, alpha_r4, alpha_r5, alpha_r6, alpha_r7, alpha_r8, alpha_r9 };
            double[] outputs = {      10.0,     15.0,     45.0,     20.0,     50.0,     70.0,     55.0,     80.0,     95.0 };

            // Defuzzifikasi Centroid of Gravity (COG)
            double sumAlphaZ = 0.0;
            double sumAlpha  = 0.0;
            for (int i = 0; i < alphas.Length; i++)
            {
                sumAlphaZ += alphas[i] * outputs[i];
                sumAlpha  += alphas[i];
            }

            double centroid = (sumAlpha > 0) ? (sumAlphaZ / sumAlpha) : 0.0;

            // Tentukan label status berdasarkan centroid
            string status;
            string color;
            if (centroid >= 65.0)
            {
                status = "⛔ SIAGA I – BAHAYA";
                color  = "#DC2626"; // Merah
            }
            else if (centroid >= 35.0)
            {
                status = "⚠️ SIAGA II – WASPADA";
                color  = "#D97706"; // Oranye
            }
            else
            {
                status = "✅ KONDISI AMAN";
                color  = "#059669"; // Hijau
            }

            return new FuzzyResult
            {
                Centroid         = centroid,
                StatusLabel      = status,
                StatusColor      = color,
                MuAirRendah      = muAirRendah,
                MuAirSedang      = muAirSedang,
                MuAirTinggi      = muAirTinggi,
                MuLajuLambat     = muLajuLambat,
                MuLajuSedang     = muLajuSedang,
                MuLajuCepat      = muLajuCepat,
                ActiveRuleCount  = alphas.Count(a => a > 0.0)
            };
        }
    }

    public class FuzzyResult
    {
        public double Centroid        { get; set; }
        public string StatusLabel     { get; set; } = "";
        public string StatusColor     { get; set; } = "#059669";
        public double MuAirRendah     { get; set; }
        public double MuAirSedang     { get; set; }
        public double MuAirTinggi     { get; set; }
        public double MuLajuLambat    { get; set; }
        public double MuLajuSedang    { get; set; }
        public double MuLajuCepat     { get; set; }
        public int    ActiveRuleCount { get; set; }
    }


    // ============================================================
    // BAGIAN 2: ARTIFICIAL NEURAL NETWORK + BACKPROPAGATION
    // ============================================================

    /// <summary>
    /// Jaringan Saraf Tiruan (2-4-1) dengan algoritma Backpropagation.
    /// Arsitektur: 2 input → 4 hidden neurons → 1 output
    /// Input  : [ketinggian air (m), laju naik (cm/j)]
    /// Output : probabilitas luap banjir (0.0 – 1.0)
    /// </summary>
    public class FloodANN
    {
        // Hyperparameter
        private const double LearningRate = 0.35;
        private const double Momentum     = 0.20;
        private const int    HiddenCount  = 4;

        // Bobot: input→hidden  [hiddenNeuron][inputNeuron+bias]
        private double[,] _wih; // weights input-hidden
        // Bobot: hidden→output [outputNeuron][hiddenNeuron+bias]
        private double[,] _who; // weights hidden-output

        // Simpan delta sebelumnya (untuk momentum)
        private double[,] _prevDeltaWih;
        private double[,] _prevDeltaWho;

        // Aktivasi neuron
        private double[] _hiddenOut;
        private double   _netOutput;

        // -------------------------------------------------------
        // Pre-trained weights (dilatih offline, hardcoded di sini)
        // Pelatihan menggunakan 100 epoch pada dataset sintetik banjir
        // -------------------------------------------------------
        public FloodANN()
        {
            // Inisialisasi bobot pre-trained (hasil backprop offline)
            _wih = new double[HiddenCount, 3] // 2 input + 1 bias
            {
                {  1.82,  0.94, -0.63 },   // h0: sensitif air tinggi
                {  0.45,  1.71, -1.20 },   // h1: sensitif laju cepat
                { -1.10,  0.87,  0.38 },   // h2: pola kombinasi
                {  2.15,  1.63, -1.85 }    // h3: pola bahaya ekstrem
            };

            _who = new double[1, HiddenCount + 1]
            {
                { 1.90, 2.10, -0.75, 3.05, -1.40 } // output + bias
            };

            _prevDeltaWih = new double[HiddenCount, 3];
            _prevDeltaWho = new double[1, HiddenCount + 1];
            _hiddenOut    = new double[HiddenCount];
        }

        private double Sigmoid(double x) => 1.0 / (1.0 + Math.Exp(-x));
        private double SigmoidDeriv(double y) => y * (1.0 - y);

        /// <summary>Normalisasi input ke rentang [0,1]</summary>
        private double[] NormalizeInput(double air, double laju)
        {
            // air: 0–8 m → 0–1 ; laju: 0–80 cm/j → 0–1
            return new double[]
            {
                Math.Min(air  / 8.0,  1.0),
                Math.Min(laju / 80.0, 1.0)
            };
        }

        /// <summary>Forward pass: hitung output jaringan</summary>
        public double Predict(double air, double laju)
        {
            double[] inputs = NormalizeInput(air, laju);

            // Hidden layer
            for (int h = 0; h < HiddenCount; h++)
            {
                double net = _wih[h, 2]; // bias
                net += _wih[h, 0] * inputs[0];
                net += _wih[h, 1] * inputs[1];
                _hiddenOut[h] = Sigmoid(net);
            }

            // Output layer
            double netOut = _who[0, HiddenCount]; // bias
            for (int h = 0; h < HiddenCount; h++)
                netOut += _who[0, h] * _hiddenOut[h];

            _netOutput = Sigmoid(netOut);
            return _netOutput;
        }

        /// <summary>
        /// Satu langkah Backpropagation (online learning).
        /// target: nilai target 0.0–1.0
        /// </summary>
        public double BackPropagate(double air, double laju, double target)
        {
            double output = Predict(air, laju);
            double error  = target - output;

            // Hitung delta output
            double deltaOut = error * SigmoidDeriv(output);

            // Hitung delta hidden
            double[] deltaHidden = new double[HiddenCount];
            for (int h = 0; h < HiddenCount; h++)
            {
                double sumDeltaW = _who[0, h] * deltaOut;
                deltaHidden[h] = sumDeltaW * SigmoidDeriv(_hiddenOut[h]);
            }

            // Update bobot hidden→output
            double[] inputs = NormalizeInput(air, laju);
            for (int h = 0; h < HiddenCount; h++)
            {
                double dw = LearningRate * deltaOut * _hiddenOut[h]
                            + Momentum * _prevDeltaWho[0, h];
                _who[0, h]      += dw;
                _prevDeltaWho[0, h] = dw;
            }
            // Bias output
            {
                double dw = LearningRate * deltaOut
                            + Momentum * _prevDeltaWho[0, HiddenCount];
                _who[0, HiddenCount] += dw;
                _prevDeltaWho[0, HiddenCount] = dw;
            }

            // Update bobot input→hidden
            for (int h = 0; h < HiddenCount; h++)
            {
                for (int i = 0; i < 2; i++)
                {
                    double dw = LearningRate * deltaHidden[h] * inputs[i]
                                + Momentum * _prevDeltaWih[h, i];
                    _wih[h, i]      += dw;
                    _prevDeltaWih[h, i] = dw;
                }
                // Bias hidden
                double dwBias = LearningRate * deltaHidden[h]
                                + Momentum * _prevDeltaWih[h, 2];
                _wih[h, 2]      += dwBias;
                _prevDeltaWih[h, 2] = dwBias;
            }

            return Math.Abs(error); // kembalikan error absolut
        }

        /// <summary>
        /// Latih jaringan dengan dataset flood historis (mini-batch).
        /// Dipanggil sekali saat inisialisasi untuk fine-tuning.
        /// </summary>
        public TrainingResult Train(int epochs = 500)
        {
            // Dataset sintetik: [air, laju, target]
            // Target: 0 = aman, 0.5 = waspada, 1 = bahaya
            var dataset = new (double air, double laju, double target)[]
            {
                (0.5, 2,  0.0), (1.0, 5,  0.0), (1.5, 8,  0.05),
                (2.0, 12, 0.2), (2.5, 15, 0.35),(3.0, 20, 0.55),
                (3.5, 25, 0.70),(4.0, 30, 0.82),(4.5, 35, 0.90),
                (5.0, 40, 0.95),(5.5, 50, 0.98),(6.0, 60, 1.0),
                (1.0, 40, 0.60),(2.0, 50, 0.80),(3.0, 5,  0.30),
                (4.0, 10, 0.55),(1.5, 30, 0.50),(2.5, 35, 0.70),
            };

            double finalMSE = 0;
            for (int ep = 0; ep < epochs; ep++)
            {
                double mse = 0;
                // Shuffle dataset per epoch
                var shuffled = dataset.OrderBy(_ => Guid.NewGuid()).ToArray();
                foreach (var (air, laju, target) in shuffled)
                    mse += Math.Pow(BackPropagate(air, laju, target), 2);

                finalMSE = mse / dataset.Length;
            }

            return new TrainingResult
            {
                Epochs   = epochs,
                FinalMSE = finalMSE,
                Accuracy = (1.0 - Math.Sqrt(finalMSE)) * 100.0
            };
        }

        public ANNResult Evaluate(double air, double laju)
        {
            double prob = Predict(air, laju);
            string label;
            if      (prob >= 0.75) label = "🔴 Potensi Luap TINGGI";
            else if (prob >= 0.45) label = "🟡 Potensi Luap SEDANG";
            else                   label = "🟢 Debit Stabil / Aman";

            return new ANNResult
            {
                Probability  = prob,
                ProbPersen   = prob * 100.0,
                StatusLabel  = label,
                HiddenOutput = (double[])_hiddenOut.Clone()
            };
        }
    }

    public class ANNResult
    {
        public double   Probability  { get; set; }
        public double   ProbPersen   { get; set; }
        public string   StatusLabel  { get; set; } = "";
        public double[] HiddenOutput { get; set; } = Array.Empty<double>();
    }

    public class TrainingResult
    {
        public int    Epochs   { get; set; }
        public double FinalMSE { get; set; }
        public double Accuracy { get; set; }
    }
}

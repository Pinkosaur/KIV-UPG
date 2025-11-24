using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.VisualElements;
using LiveChartsCore.SkiaSharpView.WinForms;
using SkiaSharp;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace SP_UPG
{
    /// <summary>
    /// Formulare pro zobrazeni grafu elektrickeho pole.
    /// </summary>
    public partial class ProbeGraphForm : Form
    {
        private CartesianChart chart; // Graf pro vykreslovani
        private ObservableCollection<double> fieldHistory; // Historie intenzit elektrickeho pole

        /// <summary>
        /// Konstruktor inicializuje formulare, nastavuje velikost, pozici
        /// a volani metody pro inicializaci grafu.
        /// </summary>
        public ProbeGraphForm()
        {
            InitializeComponent();
            this.Text = "Graf elektrickeho pole"; // Nastaveni titulku okna
            this.Size = new Size(600, 450); // Velikost formulare
            this.StartPosition = FormStartPosition.Manual; // Rucni pozice

            // Ziskani velikosti obrazovky a nastaveni pozice formulare
            int screenWidth = Screen.PrimaryScreen.WorkingArea.Width;
            int screenHeight = Screen.PrimaryScreen.WorkingArea.Height;
            this.Location = new Point(screenWidth - this.Width - 20, 20);

            // Inicializace kolekce pro ukladani hodnot intenzity
            fieldHistory = new ObservableCollection<double>();

            // Inicializace grafu
            InitializeChart();
        }

        /// <summary>
        /// Inicializuje graf a nastavuje jeho parametry, vcetne os, legendy a serie.
        /// </summary>
        private void InitializeChart()
        {
            chart = new CartesianChart
            {
                Dock = DockStyle.Fill, // Rozlozeni grafu na celou plochu formulare
                Series = new ObservableCollection<ISeries>
            {
                new LineSeries<double>
                {
                    Name = "Intenzita u sondy 2", // Popisek serie
                    Values = fieldHistory, // Hodnoty z historie intenzit
                    LineSmoothness = 0.5, // Vyhlazeni linie
                    Fill = null, // Bez vyplne pod carou
                    Stroke = new SolidColorPaint(SKColors.Blue) { StrokeThickness = 2 }, // Barva a tloustka linie
                    GeometrySize = 4, // Velikost bodu
                    GeometryFill = new SolidColorPaint(SKColors.Red), // Vypln bodu
                    GeometryStroke = new SolidColorPaint(SKColors.Red) // Ohraniceni bodu
                }
            },
                XAxes = new List<Axis>
            {
                new Axis
                {
                    Name = "Cas (s)", // Popisek osy X
                    LabelsRotation = -60, // Rotace popisku
                    MinStep = 1, // Minimalni krok osy
                    NamePaint = new SolidColorPaint(SKColors.Black), // Barva popisku osy
                    LabelsPaint = new SolidColorPaint(SKColors.Gray), // Barva popisku hodnot
                    Labels = new List<string>() // Popisky hodnot na ose
                }
            },
                YAxes = new List<Axis>
            {
                new Axis
                {
                    Name = "Intenzita (V/m e12)", // Popisek osy Y
                    NamePaint = new SolidColorPaint(SKColors.Black), // Barva popisku osy
                    LabelsPaint = new SolidColorPaint(SKColors.Gray) // Barva popisku hodnot
                }
            },
                Title = new LabelVisual
                {
                    Text = "Vyvoj intenzity elektrickeho pole v case", // Titulek grafu
                    TextSize = 16, // Velikost pisma
                    Paint = new SolidColorPaint(SKColors.Black) // Barva titulku
                },
                LegendPosition = LiveChartsCore.Measure.LegendPosition.Bottom // Pozice legendy
            };

            // Pridani grafu do formulare
            this.Controls.Add(chart);
        }

        /// <summary>
        /// Pridava hodnotu intenzity elektrickeho pole do historie
        /// a aktualizuje popisky osy X s casovymi hodnotami.
        /// </summary>
        /// <param name="intensity">Hodnota intenzity elektrickeho pole.</param>
        public void AddFieldIntensity(double intensity)
        {
            fieldHistory.Add(intensity); // Pridani hodnoty do historie
            var timeLabels = chart.XAxes.First().Labels.Cast<string>().ToList();
            timeLabels.Add((fieldHistory.Count * 0.1).ToString("0.0")); // Pridani casoveho popisku
            chart.XAxes.First().Labels = timeLabels; // Aktualizace popisku osy X
        }

        /// <summary>
        /// Vymaze vsechny hodnoty z historie intenzity elektrickeho pole.
        /// </summary>
        public void ClearFieldHistory()
        {
            fieldHistory.Clear(); // Smazani historie hodnot
        }
    }


}


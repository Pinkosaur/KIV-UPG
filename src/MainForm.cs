using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace SP_UPG
{
    public partial class MainForm : Form
    {
        // Aktuální čas simulace, udržuje informace o uplynulém čase
        private double currentTime = 0;

        // Krok času pro simulaci dynamiky (v sekundách)
        private const double timeStep = 0.1;

        // Dynamické funkce, které vrací hodnoty náboje Q1 a Q2 v čase t
        private double Q1(double t) => 1 + 0.5 * Math.Sin(Math.PI / 2 * t);
        private double Q2(double t) => 1 - 0.5 * Math.Sin(Math.PI / 2 * t);

        // Index vybraného náboje, který je přesouván uživatelem (null, pokud žádný není vybrán)
        private int? selectedChargeIndex = null;

        // Posun myši od středu náboje, umožňuje správné přesouvání při kliknutí a tažení
        private PointF mouseOffset;

        // Instance okna grafu pro zobrazení dat sondy (null, pokud není aktivní)
        private ProbeGraphForm? graphForm = null;

        // Přednastavené scénáře obsahující konfigurace nábojů a jejich souřadnic
        private readonly double[][][] scenario = {
            new[] { new[] {1.0, 0.0, 0.0} }, // Scénář 0: jeden náboj
            new[] { new[] { 1.0, -1.0, 0.0 }, new[] { 1.0, 1.0, 0.0 } }, // Scénář 1: dva náboje
            new[] { new[] {-1.0, -1.0, 0.0 }, new[] { 2.0, 1.0, 0.0 } }, // Scénář 2: dva náboje s různými hodnotami
            new[] { new[] { 1.0, -1.0, -1.0 }, new[] { 2.0, 1.0, -1.0 }, new[] {-3.0, 1.0, 1.0 }, new[] {-4.0, -1.0, 1.0 } }, // Scénář 3: čtyři náboje
            new[] { new[] { 1.0, -1.0, 0.0 }, new[] { 1.0, 1.0, 0.0 } } // Scénář 4: náboje s dynamikou
        };

        // Index aktuálního scénáře (výchozí je 0)
        private int scenarioIndex;

        // Minimální a maximální hodnoty os X a Y ve světových souřadnicích
        private double x_min, x_max, y_min, y_max;

        // Šířka a výška světa v souřadnicích
        private int world_width, world_height;

        // Pole bodů (nábojů) v aktuálním scénáři
        private double[][] points;

        // Výchozí hustota mřížky (počet pixelů mezi body) v osách X a Y
        private int gridSpacingX = 5;
        private int gridSpacingY = 5;

        // Hustota šipek pole v osách X a Y
        private int arrowSpacingX;
        private int arrowSpacingY;

        // Seznam bodů mřížky (pro zobrazení mřížky)
        private List<PointF> gridPoints = new();

        // Časovač pro aktualizaci polohy sondy
        private System.Windows.Forms.Timer probeTimer;

        // Aktuální úhel otáčení sondy (v radiánech)
        private double probeAngle = 0;

        // Úhlová rychlost sondy (v radiánech za sekundu)
        private const double angularVelocity = Math.PI / 6;

        // Poloměr kruhové trajektorie sondy
        private const double probeRadius = 1;

        // Souřadnice druhé sondy (null, pokud není umístěna)
        private double[] secondProbePosition = null;

        // Historie intenzit elektrického pole v místě druhé sondy
        private List<double> secondProbeFieldHistory = new List<double>();

        /// <summary>
        /// Konstruktor hlavní třídy, inicializuje grafické komponenty a nastavuje počáteční hodnoty.
        /// </summary>
        /// <param name="scenarioIndex">Index výchozího scénáře (0 až počet scénářů - 1).</param>
        /// <param name="spacingX">Hustota mřížky v osách X (výchozí je 50 pixelů).</param>
        /// <param name="spacingY">Hustota mřížky v osách Y (výchozí je 50 pixelů).</param>
        public MainForm(int scenarioIndex = 0, int spacingX = 50, int spacingY = 50)
        {
            InitializeComponent();

            // Inicializace hustoty šipek pole
            this.arrowSpacingX = spacingX;
            this.arrowSpacingY = spacingY;

            // Minimální velikost okna aplikace
            this.MinimumSize = new Size(800, 600);

            // Připojení obslužných metod událostí myši k vykreslovacímu panelu
            drawingPanel.MouseDown += drawingPanel_MouseDown;
            drawingPanel.MouseMove += drawingPanel_MouseMove;
            drawingPanel.MouseUp += drawingPanel_MouseUp;
            drawingPanel.MouseDoubleClick += drawingPanel_MouseDoubleClick;

            // Nastavení scénáře na základě zadaného indexu
            if (scenarioIndex < 0 || scenarioIndex >= scenario.Length)
            {
                this.scenarioIndex = 0; // Výchozí scénář, pokud je index mimo rozsah
            }
            else
            {
                this.scenarioIndex = scenarioIndex;
            }

            // Načtení bodů zvoleného scénáře
            points = scenario[this.scenarioIndex];

            // Výpočet hranic os X a Y (rozšířené o 2 jednotky)
            x_min = points.Min(p => p[1]) - 2;
            x_max = points.Max(p => p[1]) + 2;
            y_min = points.Min(p => p[2]) - 2;
            y_max = points.Max(p => p[2]) + 2;

            // Nastavení rozměrů světa
            world_width = (int)(x_max - x_min);
            world_height = (int)(y_max - y_min);

            // Inicializace časovače pro aktualizaci sondy
            probeTimer = new System.Windows.Forms.Timer
            {
                Interval = 100 // Interval 100 ms
            };
            probeTimer.Tick += ProbeTimer_Tick;
            probeTimer.Start();

            UpdateGridPoints();
        }

        /// <summary>
        /// Obslužná rutina události časovače pro aktualizaci pozice sondy.
        /// </summary>
        /// <param name="sender">Objekt, který vyvolává událost (Timer).</param>
        /// <param name="e">Argumenty události časovače (Timer tick).</param>
        private void ProbeTimer_Tick(object sender, EventArgs e)
        {
            // Zvýšení úhlu otáčení sondy na základě úhlové rychlosti a intervalu časovače
            probeAngle += angularVelocity * probeTimer.Interval / 1000.0;

            // Pokud úhel přesáhne 2π (360°), je resetován do intervalu 0–2π
            if (probeAngle > 2 * Math.PI) probeAngle -= 2 * Math.PI;

            // Pokud je druhá sonda umístěna, aktualizuje se historie její intenzity pole
            if (secondProbePosition != null)
            {
                // Výpočet elektrického pole v pozici druhé sondy
                double[] field = CalculateElectricField(secondProbePosition[0], secondProbePosition[1]);

                // Vypočítání velikosti (magnitudy) elektrického pole a přepočet na škálovanou jednotku
                double magnitude = Math.Sqrt(field[0] * field[0] + field[1] * field[1]) * 8.987742; // Převodní koeficient

                // Přidání aktuální velikosti pole do historie
                secondProbeFieldHistory.Add(magnitude);

                // Pokud je okno grafu otevřené a stále aktivní, aktualizuje se graf s novou hodnotou
                if (graphForm != null && !graphForm.IsDisposed)
                {
                    graphForm.AddFieldIntensity(magnitude);
                }
            }

            // Aktualizace času (currentTime) pouze pro scénář 4, kde se nabití mění v čase
            if (scenarioIndex == 4)
            {
                currentTime += timeStep;
            }

            // Překreslení panelu pro zobrazení aktuálního stavu
            drawingPanel.Invalidate();
        }

        /// <summary>
        /// Obslužná metoda pro vykreslení panelu.
        /// Zahrnuje kreslení pozadí, šipek, nábojů, sond a legendy.
        /// </summary>
        /// <param name="sender">Odesílatel události (obvykle panel).</param>
        /// <param name="e">Data události Paint.</param>
        private void drawingPanel_Paint(object? sender, PaintEventArgs e)
        {
            var g = e.Graphics;

            // Přizpůsobení měřítka a centrování
            double scale_x = (double)drawingPanel.Width / world_width;
            double scale_y = (double)drawingPanel.Height / world_height;
            double scale = Math.Min(scale_x, scale_y);

            float offsetX = (float)((drawingPanel.Width - world_width * scale) / 2);
            float offsetY = (float)((drawingPanel.Height - world_height * scale) / 2);

            // Vykreslení pozadí
            int gridSpacingX = 3; // Hustota mřížky
            int gridSpacingY = 3;
            RenderBackground(g, gridSpacingX, gridSpacingY, offsetX, offsetY, scale);

            // Vykreslení šipek
            MakeArrowGrid(g, arrowSpacingX, arrowSpacingY, offsetX, offsetY, scale);

            // Kreslení jednotlivých nábojů
            for (int i = 0; i < points.Length; i++)
            {
                DrawCharge(points[i], g, scale, offsetX, offsetY, i);
            }

            // Kreslení sond
            DrawProbes(g, offsetX, offsetY, scale);

            // Zobrazení legendy
            DrawLegend(g);

            // Zajištění plynulého vykreslování panelu
            typeof(Panel).InvokeMember("DoubleBuffered",
                BindingFlags.SetProperty | BindingFlags.Instance | BindingFlags.NonPublic,
                null, drawingPanel, new object[] { true });
        }

        /// <summary>
        /// Renderuje pozadi s barevnym zobrazenim intenzity elektrickeho pole.
        /// </summary>
        /// <param name="g">Graficky objekt pouzity pro vykreslovani.</param>
        /// <param name="gridSpacingX">Rozestup mezi body site v ose X.</param>
        /// <param name="gridSpacingY">Rozestup mezi body site v ose Y.</param>
        /// <param name="offsetX">Posun vykreslovani v ose X.</param>
        /// <param name="offsetY">Posun vykreslovani v ose Y.</param>
        /// <param name="scale">Meritko prevodu mezi svetovymi a obrazovkovymi souradnicemi.</param>
        private void RenderBackground(Graphics g, int gridSpacingX, int gridSpacingY, float offsetX, float offsetY, double scale)
        {
            double maxMagnitude = 5; // Maximální intenzita elektrického pole pro normalizaci
            double minMagnitude = 0.01; // Minimální hodnota pro logaritmickou transformaci

            for (int gx = 0; gx <= drawingPanel.Width; gx += gridSpacingX)
            {
                for (int gy = 0; gy <= drawingPanel.Height; gy += gridSpacingY)
                {
                    // Převod souřadnic obrazovky na světové souřadnice
                    double worldX = x_min + (gx - offsetX) / scale;
                    double worldY = y_max - (gy - offsetY) / scale;

                    // Výpočet intenzity elektrického pole
                    double[] eField = CalculateElectricField(worldX, worldY);
                    double eMagnitude = Math.Sqrt(eField[0] * eField[0] + eField[1] * eField[1]);

                    // Normalizace intenzity pomocí přizpůsobené logaritmické transformace
                    double adjustedMagnitude = Math.Log10(1 + (eMagnitude - minMagnitude) / maxMagnitude) / Math.Log10(10); // Custom log scale
                    double normalizedMagnitude = Math.Pow(adjustedMagnitude, 0.7); // Raise to power <1 to emphasize mid-range values

                    Color fieldColor = MapFieldToColor(normalizedMagnitude);

                    // Vykreslení barevného obdélníku
                    using (SolidBrush brush = new SolidBrush(fieldColor))
                    {
                        g.FillRectangle(brush, gx, gy, gridSpacingX + 1, gridSpacingY + 1);
                    }
                }
            }
        }

        /// <summary>
        /// Vykresluje mrizku s sipkami reprezentujicimi smer elektrickeho pole.
        /// </summary>
        /// <param name="g">Graficky objekt pouzity pro vykreslovani.</param>
        /// <param name="arrowSpacingX">Rozestup mezi sipkami v ose X.</param>
        /// <param name="arrowSpacingY">Rozestup mezi sipkami v ose Y.</param>
        /// <param name="offsetX">Posun vykreslovani v ose X.</param>
        /// <param name="offsetY">Posun vykreslovani v ose Y.</param>
        /// <param name="scale">Meritko prevodu mezi svetovymi a obrazovkovymi souradnicemi.</param>
        private void MakeArrowGrid(Graphics g, int arrowSpacingX, int arrowSpacingY, float offsetX, float offsetY, double scale)
        {
            float arrowMaxLength = Math.Min(arrowSpacingX, arrowSpacingY) * 0.8f; // Maximalni delka sipky
            float arrowLength = Math.Min(25, arrowMaxLength); // Fixni delka sipky

            for (int gx = arrowSpacingX; gx <= drawingPanel.Width - 3 * arrowSpacingX / 4; gx += arrowSpacingX)
            {
                for (int gy = arrowSpacingY; gy <= drawingPanel.Height - 3 * arrowSpacingY / 4; gy += arrowSpacingY)
                {
                    // Prevod souradnic obrazovky na svetove souradnice
                    double worldX = x_min + (gx - offsetX) / scale;
                    double worldY = y_max - (gy - offsetY) / scale;

                    // Vypocet intenzity elektrickeho pole
                    double[] eField = CalculateElectricField(worldX, worldY);
                    double magnitude = Math.Sqrt(eField[0] * eField[0] + eField[1] * eField[1]);
                    if (magnitude < 1e-12) continue; // Preskoceni zanedbatelnych poli

                    // Normalizace vektoru pole
                    double unitX = eField[0] / magnitude;
                    double unitY = -eField[1] / magnitude; // Inverze Y pro souradnice obrazovky

                    // Vypocet startu a konce sipky
                    float startX = gx - (float)(unitX * arrowLength / 2);
                    float startY = gy - (float)(unitY * arrowLength / 2);
                    float endX = gx + (float)(unitX * arrowLength / 2);
                    float endY = gy + (float)(unitY * arrowLength / 2);

                    // Vykresleni sipky pomoci metody DrawGridArrow
                    DrawGridArrow(g, startX, startY, endX, endY, Color.FromArgb(150, Color.Black));
                }
            }
        }

        /// <summary>
        /// Vykresluje elektricky naboj ve forme kruhu s gradientem.
        /// </summary>
        /// <param name="values">Hodnoty reprezentujici naboj a jeho pozici.</param>
        /// <param name="g">Graficky objekt pouzity pro vykreslovani.</param>
        /// <param name="scale">Meritko prevodu mezi svetovymi a obrazovkovymi souradnicemi.</param>
        /// <param name="offsetX">Posun vykreslovani v ose X.</param>
        /// <param name="offsetY">Posun vykreslovani v ose Y.</param>
        /// <param name="chargeIndex">Index naboje pro urceni jeho hodnoty.</param>
        private void DrawCharge(double[] values, Graphics g, double scale, float offsetX, float offsetY, int chargeIndex)
        {
            double charge;

            // Dynamicke urceni hodnoty naboje pro scenar 4
            if (scenarioIndex == 4)
            {
                if (chargeIndex == 0) charge = Q1(currentTime);
                else if (chargeIndex == 1) charge = Q2(currentTime);
                else charge = values[0];
            }
            else
            {
                charge = values[0]; // Staticky naboj pro jine scenare
            }

            // Vypocet polomeru na zaklade velikosti naboje
            double baseRadius = Math.Abs(charge) * 0.08;
            double maxRadius = Math.Min(drawingPanel.Width, drawingPanel.Height) * 0.2;
            double minRadius = maxRadius * 0.03f;
            double r = Math.Max(minRadius, Math.Min(baseRadius * scale, maxRadius));

            // Vypocet pozice kruhu
            double x = (values[1] - x_min) * scale + offsetX;
            double y = (y_max - values[2]) * scale + offsetY;

            // Vytvoreni gradientniho kruhu
            RectangleF ellipseBounds = new RectangleF((float)(x - r), (float)(y - r), (float)(2 * r), (float)(2 * r));
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(ellipseBounds);
                using (PathGradientBrush gradientBrush = new PathGradientBrush(path))
                {
                    gradientBrush.CenterPoint = new PointF((float)(x - r * 0.3), (float)(y - r * 0.3));
                    if (charge >= 0)
                    {
                        gradientBrush.CenterColor = Color.FromArgb(255, 255, 150, 150);
                        gradientBrush.SurroundColors = new[] { Color.Red };
                    }
                    else
                    {
                        gradientBrush.CenterColor = Color.FromArgb(255, 150, 150, 255);
                        gradientBrush.SurroundColors = new[] { Color.Blue };
                    }
                    g.FillEllipse(gradientBrush, ellipseBounds);
                }
            }

            // Nakresleni okraje kruhu
            using (Pen outlinePen = new Pen(Color.Black, 1))
            {
                g.DrawEllipse(outlinePen, ellipseBounds);
            }

            // Zobrazeni hodnoty naboje jako popisku
            g.DrawString($"{charge:F2}", new Font("Arial", 8), Brushes.Black, (float)(x + r), (float)(y - r));
        }

        /// <summary>
        /// Vykresluje sondy včetně směru elektrického pole a jeho intenzity.
        /// Metoda podporuje zobrazení až dvou sond a uchovává historii intenzit pole pro druhou sondu.
        /// </summary>
        /// <param name="g">Grafický objekt pro kreslení.</param>
        /// <param name="offsetX">Posun na ose X pro zobrazení.</param>
        /// <param name="offsetY">Posun na ose Y pro zobrazení.</param>
        /// <param name="scale">Měřítko převádějící světové souřadnice na obrazovkové.</param>
        private void DrawProbes(Graphics g, float offsetX, float offsetY, double scale)
        {
            // Hlavní sonda
            double probeX = probeRadius * Math.Cos(probeAngle); // Souřadnice X sondy
            double probeY = probeRadius * Math.Sin(probeAngle); // Souřadnice Y sondy

            // Vykreslení kruhu sondy
            g.FillEllipse(Brushes.White, (float)((probeX - x_min) * scale + offsetX - 5),
                          (float)((y_max - probeY) * scale + offsetY - 5), 10, 10);

            // Výpočet elektrického pole v místě sondy
            double[] probeField = CalculateElectricField(probeX, probeY);
            double fieldMagnitude = Math.Sqrt(probeField[0] * probeField[0] + probeField[1] * probeField[1]); // Velikost pole
            double normalizedEx = probeField[0] / fieldMagnitude; // Jednotkový vektor X
            double normalizedEy = probeField[1] / fieldMagnitude; // Jednotkový vektor Y

            // Vykreslení směru elektrického pole jako šipky
            DrawArrow(
                g,
                (float)((probeX - x_min) * scale + offsetX),
                (float)((y_max - probeY) * scale + offsetY),
                (float)(normalizedEx),
                (float)(normalizedEy),
                0.5f,
                Color.White
            );

            // Zobrazení intenzity elektrického pole jako textu
            double probeMagnitude = fieldMagnitude * 8.987742; // Přepočet na vhodné jednotky
            g.DrawString($"|E| = {probeMagnitude:F2}e12 V/m", new Font("Arial", 8), Brushes.Black,
                         (float)((probeX - x_min) * scale + offsetX),
                         (float)((y_max - probeY) * scale + offsetY - 20));

            // Druhá sonda (pokud existuje)
            if (secondProbePosition != null)
            {
                // Vykreslení druhé sondy a výpočet elektrického pole
                float secondProbeScreenX = (float)((secondProbePosition[0] - x_min) * scale + offsetX);
                float secondProbeScreenY = (float)((y_max - secondProbePosition[1]) * scale + offsetY);
                g.FillRectangle(Brushes.Black, secondProbeScreenX - 5, secondProbeScreenY - 5, 10, 10);

                double[] secondProbeField = CalculateElectricField(secondProbePosition[0], secondProbePosition[1]);
                double magnitude = Math.Sqrt(secondProbeField[0] * secondProbeField[0] + secondProbeField[1] * secondProbeField[1]);

                if (magnitude > 1e-12) // Ošetření dělení nulou
                {
                    secondProbeField[0] /= magnitude;
                    secondProbeField[1] /= magnitude;
                }

                // Vykreslení šipky směru pole
                double fixedArrowLength = 0.005; // Délka šipky
                float arrowEndX = secondProbeScreenX + (float)(secondProbeField[0] * fixedArrowLength * scale);
                float arrowEndY = secondProbeScreenY + (float)(secondProbeField[1] * fixedArrowLength * scale);
                DrawArrow(g, secondProbeScreenX, secondProbeScreenY, arrowEndX - secondProbeScreenX, arrowEndY - secondProbeScreenY, 1.0f, Color.White);

                

                // Intenzita pole a přidání do historie
                double secondProbeMagnitude = magnitude * 8.987742;
                g.DrawString($"|E| = {secondProbeMagnitude:F2}e12 V/m", new Font("Arial", 8), Brushes.Black,
                             secondProbeScreenX, secondProbeScreenY - 20);

                secondProbeFieldHistory.Add(secondProbeMagnitude);

                // Udržování historie na max. 70 položek
                if (secondProbeFieldHistory.Count > 70)
                {
                    secondProbeFieldHistory.RemoveAt(0);
                }
            }
        }

        /// <summary>
        /// Vypočítá vektor elektrického pole v dané pozici sondy (probeX, probeY).
        /// </summary>
        /// <param name="probeX">X souřadnice pozice sondy.</param>
        /// <param name="probeY">Y souřadnice pozice sondy.</param>
        /// <returns>Vektor elektrického pole (Ex, Ey) jako pole o dvou prvcích.</returns>
        private double[] CalculateElectricField(double probeX, double probeY)
        {
            // Inicializace složek vektoru elektrického pole
            double ex = 0, ey = 0;

            // Iterace přes všechny body (náboje) v aktuálním scénáři
            for (int i = 0; i < points.Length; i++)
            {
                double charge;

                // Pokud se jedná o scénář 4, nabití jsou závislá na čase
                if (scenarioIndex == 4)
                {
                    if (i == 0)
                        charge = Q1(currentTime); // První dynamický náboj q1(t)
                    else if (i == 1)
                        charge = Q2(currentTime); // Druhý dynamický náboj q2(t)
                    else
                        charge = points[i][0]; // Statické náboje pro ostatní
                }
                else
                {
                    charge = points[i][0]; // Statické náboje pro jiné scénáře
                }

                // Vypočtení rozdílů v souřadnicích (dx, dy) mezi sondou a aktuálním nábojem
                double dx = probeX - points[i][1];
                double dy = probeY - points[i][2];
                double distanceSquared = dx * dx + dy * dy; // Druhá mocnina vzdálenosti

                // Vyhnutí se dělení nulou (nepočítá se, pokud je vzdálenost téměř nulová)
                if (distanceSquared > 0.00001f)
                {
                    double distance = Math.Sqrt(distanceSquared); // Vzdálenost mezi sondou a nábojem
                    double e = charge / distanceSquared; // Coulombův zákon: intenzita pole
                    ex += e * dx / distance; // Složka v ose X
                    ey += e * dy / distance; // Složka v ose Y
                }
            }

            // Vrácení výsledného vektoru elektrického pole
            return new double[] { ex, ey };
        }

        /// <summary>
        /// Kresli sipku v zadanem bodu s danym smerem, velikosti a barvou.
        /// </summary>
        /// <param name="g">Objekt Graphics, na ktery se sipka vykresli.</param>
        /// <param name="x">X-ova souradnice pocatecniho bodu sipky.</param>
        /// <param name="y">Y-ova souradnice pocatecniho bodu sipky.</param>
        /// <param name="ex">X-ova slozka smeroveho vektoru.</param>
        /// <param name="ey">Y-ova slozka smeroveho vektoru.</param>
        /// <param name="scaleFactor">Mnozitel pro upravu delky sipky.</param>
        /// <param name="arrowColor">Barva sipky.</param>
        private void DrawArrow(Graphics g, float x, float y, float ex, float ey, float scaleFactor, Color arrowColor)
        {
            // Vypocet velikosti vektoru
            float magnitude = (float)Math.Sqrt(ex * ex + ey * ey);
            if (magnitude == 0) return; // Pokud je velikost vektoru nulova, vykreslovani ukoncime

            // Normalizace vektoru na jednotkovy smer
            float directionX = ex / magnitude;
            float directionY = ey / magnitude;

            // Vypocet vzdalenosti k okrajum obrazovky
            float maxX = drawingPanel.Width - x;
            float maxY = drawingPanel.Height - y;
            float tMaxX = (directionX > 0) ? (maxX / directionX) : ((directionX < 0) ? (x / -directionX) : float.MaxValue);
            float tMaxY = (directionY > 0) ? (maxY / directionY) : ((directionY < 0) ? (y / -directionY) : float.MaxValue);

            // Zjisteni maximalniho meritka pro vektor uvnitr plochy
            float maxScale = Math.Min(tMaxX, tMaxY);
            float desiredScale = Math.Min(maxScale, magnitude * scaleFactor * 60);

            // Upravime velikost vektoru
            ex = directionX * desiredScale;
            ey = directionY * desiredScale;

            // Vlastnosti sipky
            float arrowheadSize = 7; // Velikost koncovych carek sipky
            Pen arrowPen = new Pen(arrowColor, 1);

            // Vypocet koncoveho bodu sipky
            float endX = x + ex;
            float endY = y - ey; // Invertovana osa Y

            // Kresleni hlavni linie sipky
            g.DrawLine(arrowPen, x, y, endX, endY);

            // Vypocet uhlu hlavni linie sipky
            float angle = (float)Math.Atan2(ey, ex);

            // Vypocet souradnic koncovych cipecku sipky
            float arrowAngle1 = angle + (float)Math.PI / 6; // 30 stupnu vpravo
            float arrowAngle2 = angle - (float)Math.PI / 6; // 30 stupnu vlevo
            float arrowX1 = endX - arrowheadSize * (float)Math.Cos(arrowAngle1);
            float arrowY1 = endY + arrowheadSize * (float)Math.Sin(arrowAngle1);
            float arrowX2 = endX - arrowheadSize * (float)Math.Cos(arrowAngle2);
            float arrowY2 = endY + arrowheadSize * (float)Math.Sin(arrowAngle2);

            // Kresleni cipecku
            g.DrawLine(arrowPen, endX, endY, arrowX1, arrowY1);
            g.DrawLine(arrowPen, endX, endY, arrowX2, arrowY2);
        }

        /// <summary>
        /// Kresli jednoduchou sipku mezi dvema body.
        /// </summary>
        /// <param name="g">Objekt Graphics, na ktery se sipka vykresli.</param>
        /// <param name="startX">X-ova souradnice pocatecniho bodu.</param>
        /// <param name="startY">Y-ova souradnice pocatecniho bodu.</param>
        /// <param name="endX">X-ova souradnice koncoveho bodu.</param>
        /// <param name="endY">Y-ova souradnice koncoveho bodu.</param>
        /// <param name="arrowColor">Barva sipky.</param>
        private void DrawGridArrow(Graphics g, float startX, float startY, float endX, float endY, Color arrowColor)
        {
            using (Pen arrowPen = new Pen(arrowColor, 1))
            {
                // Kresleni hlavni linie sipky
                g.DrawLine(arrowPen, startX, startY, endX, endY);

                // Vypocet uhlu sipky
                double angle = Math.Atan2(endY - startY, endX - startX);
                float arrowheadSize = 4; // Velikost koncovych cipecku
                float arrowAngle1 = (float)(angle + Math.PI / 6); // 30 stupnu vpravo
                float arrowAngle2 = (float)(angle - Math.PI / 6);

                // Vypocet souradnic koncovych cipecku
                float arrowX1 = endX - arrowheadSize * (float)Math.Cos(arrowAngle1);
                float arrowY1 = endY - arrowheadSize * (float)Math.Sin(arrowAngle1);
                float arrowX2 = endX - arrowheadSize * (float)Math.Cos(arrowAngle2);
                float arrowY2 = endY - arrowheadSize * (float)Math.Sin(arrowAngle2);

                // Kresleni cipecku
                g.DrawLine(arrowPen, endX, endY, arrowX1, arrowY1);
                g.DrawLine(arrowPen, endX, endY, arrowX2, arrowY2);
            }
        }

        /// <summary>
        /// Kresli legendu barevne stupnice reprezentujici intenzitu.
        /// </summary>
        /// <param name="g">Objekt Graphics, na ktery se legenda vykresli.</param>
        private void DrawLegend(Graphics g)
        {
            int legendWidth = 20; // Sirka legendy
            int legendHeight = 200; // Vyska legendy
            int x = drawingPanel.Width - legendWidth - 10; // Pozice legendy
            int y = 10;

            for (int i = 0; i < legendHeight; i++)
            {
                // Normalizovana hodnota od 0 do 1
                double normalized = (double)i / legendHeight;

                // Ziskani barvy pro aktualni hodnotu
                Color color = MapFieldToColor(normalized);
                using (SolidBrush brush = new SolidBrush(color))
                {
                    // Vyplneni aktualniho pruhu
                    g.FillRectangle(brush, x, y + legendHeight - i, legendWidth, 1);
                }
            }

            // Kresleni ohraniceni legendy
            g.DrawRectangle(Pens.Black, x, y, legendWidth, legendHeight);

            // Popisky legendy
            g.FillRectangle(Brushes.White, x - 51, y + 2, 49, 14);
            g.FillRectangle(Brushes.White, x - 60, y + legendHeight - 14, 58, 14);
            g.DrawString("1e15 V/m", new Font("Arial", 8), Brushes.Black, x - 51, y + 2);
            g.DrawString("0.5e12 V/m", new Font("Arial", 8), Brushes.Black, x - 60, y + legendHeight - 14);
        }

        /// <summary>
        /// Aktualizuje body mrizky podle rozmeru kreslici plochy a mezery mrizky.
        /// </summary>
        private void UpdateGridPoints()
        {
            // Smaze existujici body mrizky
            gridPoints.Clear();

            // Pocet sloupcu a radku mrizky
            int numCols = drawingPanel.Width / gridSpacingX;
            int numRows = drawingPanel.Height / gridSpacingY;

            // Generuje nove body mrizky a pridava je do seznamu
            for (int i = 0; i <= numCols; i++)
            {
                for (int j = 0; j <= numRows; j++)
                {
                    float x = i * gridSpacingX;
                    float y = j * gridSpacingY;
                    gridPoints.Add(new PointF(x, y));
                }
            }
        }

        /// <summary>
        /// Obsluhuje udalost pri kliknuti mysi na kreslici panel. 
        /// Zkontroluje, zda uzivatel klikl na existujici naboj, nebo umisti novou sondu.
        /// </summary>
        /// <param name="sender">Objekt, ktery vyvolal udalost.</param>
        /// <param name="e">Data udalosti kliknuti mysi.</param>
        private void drawingPanel_MouseDown(object sender, MouseEventArgs e)
        {
            float scale = CalculateScale();
            float offsetX = CalculateOffsetX(scale);
            float offsetY = CalculateOffsetY(scale);
            bool clickedOnCharge = false;

            // Prochazi vsechny naboje a kontroluje, zda bylo kliknuto na nejaky z nich
            for (int i = 0; i < points.Length; i++)
            {
                double chargeX = (points[i][1] - x_min) * scale + offsetX;
                double chargeY = (y_max - points[i][2]) * scale + offsetY;

                // Vzdalenost od bodu kliknuti k nabiti
                float distance = (float)Math.Sqrt(Math.Pow(e.X - chargeX, 2) + Math.Pow(e.Y - chargeY, 2));
                float radius = (float)Math.Min(Math.Abs(points[i][0]) * 0.08 * scale, 0.2 * Math.Min(drawingPanel.Width, drawingPanel.Height));

                if (distance <= Math.Max(radius, 7))
                {
                    // Vyber nabiti a ulozeni posunu mysi
                    selectedChargeIndex = i;
                    mouseOffset = new PointF(e.X - (float)chargeX, e.Y - (float)chargeY);
                    clickedOnCharge = true;
                    break;
                }
            }

            // Pokud nebyl kliknut na naboj, umisti druhou sondu
            if (!clickedOnCharge && e.Button == MouseButtons.Left)
            {
                double x = (e.X - offsetX) / scale + x_min;
                double y = y_max - (e.Y - offsetY) / scale;

                secondProbePosition = new double[] { x, y };
                secondProbeFieldHistory.Clear();

                if (graphForm != null && !graphForm.IsDisposed)
                {
                    graphForm.ClearFieldHistory();
                }

                ShowGraph();

                // Aktualizuje kreslici panel
                drawingPanel.Invalidate();
            }
        }

        /// <summary>
        /// Obsluhuje udalost pri pohybu mysi. 
        /// Aktualizuje pozici vybraneho nabiti podle pozice mysi.
        /// </summary>
        /// <param name="sender">Objekt, ktery vyvolal udalost.</param>
        /// <param name="e">Data udalosti pohybu mysi.</param>
        private void drawingPanel_MouseMove(object sender, MouseEventArgs e)
        {
            if (selectedChargeIndex.HasValue && e.Button == MouseButtons.Left)
            {
                float scale = CalculateScale();
                float offsetX = CalculateOffsetX(scale);
                float offsetY = CalculateOffsetY(scale);

                // Aktualizuje pozici vybraneho nabiti
                points[selectedChargeIndex.Value][1] = (e.X - mouseOffset.X - offsetX) / scale + x_min;
                points[selectedChargeIndex.Value][2] = y_max - (e.Y - mouseOffset.Y - offsetY) / scale;

                drawingPanel.Invalidate(); // Prekresleni panelu
            }
        }

        /// <summary>
        /// Obsluhuje udalost uvolneni tlacitka mysi. 
        /// Odznaci aktualni vybrany naboj.
        /// </summary>
        /// <param name="sender">Objekt, ktery vyvolal udalost.</param>
        /// <param name="e">Data udalosti uvolneni tlacitka mysi.</param>
        private void drawingPanel_MouseUp(object sender, MouseEventArgs e)
        {
            selectedChargeIndex = null; // Odznaci naboj
        }

        /// <summary>
        /// Obsluhuje udalost dvojiteho kliknuti mysi. 
        /// Umoznuje upravit hodnotu nabiti pomoci NumericUpDown komponenty.
        /// </summary>
        /// <param name="sender">Objekt, ktery vyvolal udalost.</param>
        /// <param name="e">Data udalosti dvojiteho kliknuti mysi.</param>
        private void drawingPanel_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (scenarioIndex != 4)
            {
                float scale = CalculateScale();
                float offsetX = CalculateOffsetX(scale);
                float offsetY = CalculateOffsetY(scale);

                // Prochazi vsechny naboje a kontroluje vzdalenost od kliknuti
                for (int i = 0; i < points.Length; i++)
                {
                    double chargeX = (points[i][1] - x_min) * scale + offsetX;
                    double chargeY = (y_max - points[i][2]) * scale + offsetY;

                    float distance = (float)Math.Sqrt(Math.Pow(e.X - chargeX, 2) + Math.Pow(e.Y - chargeY, 2));
                    float radius = (float)Math.Min(Math.Abs(points[i][0]) * 0.08 * scale, 0.2 * Math.Min(drawingPanel.Width, drawingPanel.Height));

                    if (distance <= Math.Max(radius, 7))
                    {
                        // Prida NumericUpDown pro upravu hodnoty nabiti
                        NumericUpDown chargeEditor = new NumericUpDown
                        {
                            Minimum = -10,
                            Maximum = 10,
                            DecimalPlaces = 2,
                            Value = (decimal)points[i][0] == 0 ? 1 : (decimal)points[i][0],
                            Location = new Point(e.X + 10, e.Y + 10),
                            Tag = i
                        };

                        // Aktualizuje hodnotu nabiti pri zmene NumericUpDown
                        chargeEditor.ValueChanged += (s, ev) =>
                        {
                            if (chargeEditor.Value == 0)
                            {
                                chargeEditor.Value = chargeEditor.Value > 0 ? 0.01M : -0.01M; // Zabrani hodnote nula
                            }

                            points[i][0] = (double)chargeEditor.Value;
                            drawingPanel.Invalidate(); // Prekresli zmeny
                        };

                        Controls.Add(chargeEditor);
                        chargeEditor.BringToFront();
                        chargeEditor.Focus();

                        // Uzavre pri stisknuti Enter
                        chargeEditor.KeyDown += (s, ev) =>
                        {
                            if (ev.KeyCode == Keys.Enter)
                            {
                                chargeEditor.Dispose();
                                Controls.Remove(chargeEditor);
                            }
                        };

                        // Odstrani NumericUpDown po opusteni
                        chargeEditor.Leave += (s, ev) =>
                        {
                            Controls.Remove(chargeEditor);
                            chargeEditor.Dispose();
                        };

                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Vypocita meritko, ktere prevadi logicke souradnice na rozliseni kreslici plochy.
        /// </summary>
        /// <returns>Hodnota meritka jako float.</returns>
        private float CalculateScale()
        {
            // Vypocita meritko pro osy X a Y
            float scaleX = (float)drawingPanel.Width / (float)(x_max - x_min);
            float scaleY = (float)drawingPanel.Height / (float)(y_max - y_min);

            // Vrati mensi hodnotu, aby byl zachovan pomer stran
            return Math.Min(scaleX, scaleY);
        }

        /// <summary>
        /// Vypocita horizontalni posun pro centrovani vykreslovaneho obsahu v panelu.
        /// </summary>
        /// <param name="scale">Meritko pro vykreslovani.</param>
        /// <returns>Horizontalni posun jako float.</returns>
        private float CalculateOffsetX(float scale)
        {
            // Vypocita posun tak, aby byl obsah horizontalne vycentrovan
            return (drawingPanel.Width - (float)(x_max - x_min) * scale) / 2.0f;
        }

        /// <summary>
        /// Vypocita vertikalni posun pro centrovani vykreslovaneho obsahu v panelu.
        /// </summary>
        /// <param name="scale">Meritko pro vykreslovani.</param>
        /// <returns>Vertikalni posun jako float.</returns>
        private float CalculateOffsetY(float scale)
        {
            // Vypocita posun tak, aby byl obsah vertikalne vycentrovan
            return (drawingPanel.Height - (float)(y_max - y_min) * scale) / 2.0f;
        }

        //// <summary>
        /// Převádí normalizovanou hodnotu pole na odpovídající barvu.
        /// Používá logaritmické měřítko pro zjemnění gradientu.
        /// </summary>
        /// <param name="normalized">Normalizovaná hodnota v rozmezí [0, 1].</param>
        /// <returns>Barva odpovídající hodnotě pole.</returns>
        private Color MapFieldToColor(double normalized)
        {
            // Ořez normalizované hodnoty na rozmezí [0, 1]
            normalized = Math.Max(0, Math.Min(1, normalized));

            // Použití logaritmické škály
            normalized = Math.Log10(1 + 9 * normalized); // Transformace do logaritmické škály
            normalized = normalized > 0 ? normalized : 0;

            int red, green, blue;

            if (normalized < 0.5)
            {
                // Přechod od zelené do žluté (zvyšuje se červená složka)
                red = (int)(normalized * 2 * 255); // Normalizace [0, 0.5] -> [0, 255]
                green = 240;
                blue = 60;
            }
            else
            {
                // Přechod od žluté do červené (snižuje se zelená složka)
                red = 240;
                green = (int)((1 - (normalized - 0.5) * 2) * 255); // Normalizace [0.5, 1] -> [255, 0]
                blue = 60;
            }

            return Color.FromArgb(red, green, blue);
        }

        /// <summary>
        /// Zobrazi graf pole, pokud neni jiz otevren.
        /// Pokud graf existuje, prida do nej hodnoty intenzit pole.
        /// </summary>
        private void ShowGraph()
        {
            // Vytvori novou instanci formulare grafu, pokud neexistuje nebo byl uzavren
            if (graphForm == null || graphForm.IsDisposed)
            {
                graphForm = new ProbeGraphForm();

                // Prida do grafu vsechny dosavadni hodnoty intenzit pole
                foreach (var intensity in secondProbeFieldHistory)
                {
                    graphForm.AddFieldIntensity(intensity);
                }
            }

            // Zajisti, ze je graf zobrazen
            if (!graphForm.Visible)
            {
                graphForm.Show();
            }
        }

        /// <summary>
        /// Prekresli panel pri zmene jeho velikosti.
        /// </summary>
        /// <param name="sender">Objekt vyvolavajici udalost (Panel).</param>
        /// <param name="e">Udalost Resize s informacemi o nove velikosti panelu.</param>
        private void drawingPanel_Resize(object sender, EventArgs e)
        {
            UpdateGridPoints();
            this.drawingPanel.Invalidate();
        }
    }
}

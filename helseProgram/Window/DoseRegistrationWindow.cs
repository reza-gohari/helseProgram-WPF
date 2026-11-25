using helseProgram.Data;
using System.Globalization ;
using System.Windows;
using System.Windows.Controls;
using helseProgram.Modeller;
using Microsoft.EntityFrameworkCore;

/////////////////Ado////////////////////
namespace helseProgram;

public partial class DoseRegistrationWindow : Window
{
    private readonly List<MedikamentAdministrering> registrerteDoser = new();

    private readonly Dictionary<MedikamentAdministrering, string> konsentrasjonPerDose = new();

    /////Reza, Gir MainWindow tilgang til dosene
    public IReadOnlyList<MedikamentAdministrering> RegistrerteDoser => registrerteDoser;

    public DoseRegistrationWindow()
    {
        InitializeComponent();
        FyllLegemiddelliste();
        FyllVarighetslister();
        OppdaterVarighet();
        DoseTextBox.Clear();
    }
    private void FyllLegemiddelliste() //fyller legemiddellisten med legemiddler fra databasen
    {
        using var db = new AppDbContext();

        MedicationComboBox.ItemsSource = db.Medikamenter
            .AsNoTracking()
            .Include(m => m.MedikamentTyper)
            .ThenInclude(mt => mt.Virkestoffer)
            .OrderBy(m => m.MedikamentNavn)
            .ToList();

        MedicationComboBox.SelectedIndex = -1;
    }

    private void FyllVarighetslister() //Setter opp timeren for infusjoner
    {
        for (var time = 0; time <= 24; time++)
        {
            VarighetTime.Items.Add(time);
        }

        for (var minutt = 0; minutt < 60; minutt += 1)
        {
            VarighetMinutt.Items.Add(minutt.ToString("00"));
        }

        VarighetTime.SelectedIndex = 0;
        VarighetMinutt.SelectedIndex = 0;
    }

    //kontrollerer konsentrasjonsboksen i medikamentmenyen
    private void MedicationComboBoxSelect(
    object sender,
    SelectionChangedEventArgs e)
    {
        if (KonsentrasjonComboBox is null)
        {
            return;
        }

        KonsentrasjonComboBox.Items.Clear();
        KonsentrasjonComboBox.IsEnabled = false;

        if (MedicationComboBox.SelectedItem is not Medikamenter medikament)
        {
            return;
        }

        foreach (var variant in medikament.MedikamentTyper)
        {
            var konsentrasjoner = new List<string>();

            //Varienter kan innholde flere vikrestoffer
            foreach (var virkestoff in variant.Virkestoffer)
            {
                var tekst = "Ikke angitt";

                if (virkestoff.Konsentrasjon.HasValue &&
                    !string.IsNullOrWhiteSpace(virkestoff.KonsentrasjonEnhet))
                {
                    var verdi = virkestoff.Konsentrasjon.Value.ToString();
                    tekst = $"{verdi} {virkestoff.KonsentrasjonEnhet}";
                }

                konsentrasjoner.Add($"{virkestoff.VirkestoffNavn} {tekst}");
            }

            var konsentrasjon = string.Join(" + ", konsentrasjoner);

            if (string.IsNullOrWhiteSpace(konsentrasjon))
            {
                konsentrasjon = "Ikke angitt";
            }

            KonsentrasjonComboBox.Items.Add(new ComboBoxItem
            {
                Content = konsentrasjon,
                Tag = konsentrasjon
            });
        }

        if (KonsentrasjonComboBox.Items.Count == 0)
        {
            KonsentrasjonComboBox.Items.Add(new ComboBoxItem
            {
                Content = "Ikke angitt",
                Tag = "Ikke angitt"
            });
        }

        KonsentrasjonComboBox.IsEnabled = medikament.MedikamentTyper.Count > 0;
        KonsentrasjonComboBox.SelectedIndex =
            KonsentrasjonComboBox.Items.Count == 1 ? 0 : -1;
    }

    private void KontinuerligCheckBox_Endret(
        object sender,
        RoutedEventArgs e)
    {
        OppdaterVarighet();
    }

    private void OppdaterVarighet()
    {
        if (VarighetTime is null ||
            VarighetMinutt is null ||
            KontinuerligCheckBox is null)
        {
            return;
        }

        var erInfusjon = string.Equals(
            HentValgtTekst(DoseFormComboBox),
            "Infusjon",
            StringComparison.OrdinalIgnoreCase);

        KontinuerligCheckBox.IsEnabled = erInfusjon;

        if (!erInfusjon)
        {
            KontinuerligCheckBox.IsChecked = false;
        }

        var erKontinuerlig =
            KontinuerligCheckBox.IsChecked == true;

        VarighetTime.IsEnabled = erInfusjon && !erKontinuerlig;
        VarighetMinutt.IsEnabled = erInfusjon && !erKontinuerlig;
    }

    private void BekreftMedikament(object sender, RoutedEventArgs e)
    {
        //sjekke og valideringer om at alt har blir valgt og om at dato stemmer
        if (MedicationComboBox.SelectedItem is not Medikamenter valgtMedikament)
        {
            VisFeil("Velg et legemiddel.", MedicationComboBox);
            return;
        }
        if (KonsentrasjonComboBox.SelectedItem is not ComboBoxItem valgtKonsentrasjon)
        {
            VisFeil("Velg en konsentrasjon.", KonsentrasjonComboBox);
            return;
        }
        var doseform = HentValgtTekst(DoseFormComboBox);
        var dosetekst = DoseTextBox.Text.Trim();
        var klokkeslettTekst = StartTimeTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(doseform) || doseform == "Velg...")
        {
            VisFeil("Velg en doseform.", DoseFormComboBox);
            return;
        }

        if (!ErGyldigDose(dosetekst, out var dose))
        {
            VisFeil(
                "Skriv en gyldig dose større enn 0.",
                DoseTextBox);
            return;
        }
        
        if (!DateTime.TryParseExact(
                klokkeslettTekst,
                "HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var klokkeslett))
        {
            VisFeil(
                "Skriv et gyldig klokkeslett.",
                StartTimeTextBox);
            return;
        }

        if (StartDatePicker.SelectedDate is not DateTime dato)
        {
            VisFeil("Velg en startdato.", StartDatePicker);
            return;
        }

        var enhet = HentValgtTekst(DoseUnitComboBox);
        var administreringsmate =
            HentValgtTekst(AdministrationRouteComboBox);

        //Valideringer av administrasjonsmåter og tilhødrende dosetyper. bra for øving
        if (administreringsmate == "Intravenøst" &&
            doseform != "Injeksjon" &&
            doseform != "Infusjon")
        {
            VisFeil(
                "Intravenøst krever injeksjon eller infusjon.",
                DoseFormComboBox);

            return;
        }

        if (administreringsmate == "Intramuskulært" &&
            doseform != "Injeksjon")
        {
            VisFeil(
                "Intramuskulært krever injeksjon.",
                DoseFormComboBox);

            return;
        }

        if (administreringsmate == "Subkutant" &&
            doseform != "Injeksjon" &&
            doseform != "Infusjon")
        {
            VisFeil(
                "Subkutant krever injeksjon eller infusjon.",
                DoseFormComboBox);

            return;
        }

        if (doseform == "Tablett" && administreringsmate != "Oralt")
        {
            VisFeil(
                "Tablett krever oralt som administreringsmåte.",
                AdministrationRouteComboBox);

            return;
        }

        var startTid = dato.Date.Add(klokkeslett.TimeOfDay);

        var erKontinuerlig =
            doseform == "Infusjon" &&
            KontinuerligCheckBox.IsChecked == true;

        DateTime? endeTid = null;

        if (doseform == "Infusjon" && !erKontinuerlig)
        {
            var timer = (int)VarighetTime.SelectedItem;
            var minutter = int.Parse(HentValgtTekst(VarighetMinutt));
            var varighet = TimeSpan.FromMinutes(timer * 60 + minutter);
            endeTid = startTid.Add(varighet);
        }

        //Registrering av medikamenter blir lagt til i miniliste nedenfor
        var administrering = new MedikamentAdministrering
        {
            MedikamentId = valgtMedikament.MedikamentId,
            Medikament = valgtMedikament,
            Dose = dose,
            Enhet = enhet,
            AdministreringsType = doseform,
            AdministreringsMetode = administreringsmate,
            StartTid = startTid,
            EndeTid = endeTid,
            ErKontinuerlig = erKontinuerlig,
            Lokalisasjon = LocationTextBox.Text.Trim(),
            Kommentar = CommentTextBox.Text.Trim()
        };

        konsentrasjonPerDose.Add(administrering, (string)valgtKonsentrasjon.Tag);
        registrerteDoser.Add(administrering);

        //Viser de registrerte medikamentene i visningsgraden
        RegisteredDosesGrid.ItemsSource = registrerteDoser.Select(d =>
        {
            var varighetTekst = "--";

            if (d.ErKontinuerlig)
            {
                varighetTekst = "Kontinuerlig";
            }
            else if (d.EndeTid is DateTime slutt)
            {
                var varighet = slutt - d.StartTid;

                varighetTekst =
                    $"{(int)varighet.TotalHours} t {varighet.Minutes:00} min";
            }

            return new
            {
                Medication = d.Medikament.MedikamentNavn,

                Dose =
                    $"{d.Dose.ToString(CultureInfo.GetCultureInfo("nb-NO"))} {d.Enhet}",
                    //igjen dosene vises med komma som desimal

                Concentration = konsentrasjonPerDose[d],

                Administration = d.AdministreringsMetode,

                Duration = varighetTekst,
                StartTime = d.StartTid.ToString("HH:mm"),

                Comment = string.IsNullOrWhiteSpace(d.Kommentar)
                    ? "--"
                    : d.Kommentar
            };
        }).ToList();

        RegisteredDosesGrid.ScrollIntoView(
            RegisteredDosesGrid.Items[RegisteredDosesGrid.Items.Count - 1]);

        //Feltene nullstilles
        DoseTextBox.Clear(); 
        KontinuerligCheckBox.IsChecked = false;
        VarighetTime.SelectedIndex = 0;
        VarighetMinutt.SelectedIndex = 0;
        CommentTextBox.Clear();
        DoseTextBox.Focus();
    }

    private static bool ErGyldigDose(string tekst, out decimal verdi)
    {
        tekst = tekst.Replace('.', ',');
        var norsk = CultureInfo.GetCultureInfo("nb-NO");

        return decimal.TryParse(
            tekst,
            NumberStyles.AllowDecimalPoint,
            norsk,
            out verdi) && verdi > 0;
    }
    private void VisFeil(string melding, FrameworkElement felt)
    {
        //Feilvindu
        MessageBox.Show(
            this,
            melding,
            "Feil",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        felt.Focus();
    }

    private static string HentValgtTekst(ComboBox liste)
    {
        if (liste.SelectedItem is ComboBoxItem valg)
        {
            return valg.Content?.ToString() ?? "";
        }

        return liste.SelectedItem?.ToString() ?? "";
    }

    private void Lukk(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void DoseFormComboBoxSelectNy(
    object sender,
    SelectionChangedEventArgs e)
    {
        OppdaterVarighet();
    }
}

///////////////Ado////////////
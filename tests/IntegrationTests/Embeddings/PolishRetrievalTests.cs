using DocumentIntelligence.Infrastructure.Embeddings;

namespace DocumentIntelligence.IntegrationTests.Embeddings;

/// <summary>
/// Does the embedding model find the right Polish passage for a question worded differently
/// (docs/plans/rag.md, step 2)? Calls the real service, so it runs only when
/// DOCINTEL_TEST_EMBEDDINGS holds its endpoint; sign in with the Azure CLI first.
/// DOCINTEL_TEST_EMBEDDINGS_MODEL compares another deployment. All passages are invented.
/// </summary>
public sealed class PolishRetrievalTests(ITestOutputHelper output)
{
    private const int Top = 5;
    private const int RequiredHits = 27;

    [Fact]
    public async Task The_right_passage_is_in_the_top_five_for_27_of_30_questions()
    {
        var endpoint = Environment.GetEnvironmentVariable("DOCINTEL_TEST_EMBEDDINGS");
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            Assert.Skip("Set DOCINTEL_TEST_EMBEDDINGS to the Azure OpenAI endpoint to run the quality check (see CLAUDE.md).");
        }

        var options = new EmbeddingOptions { Endpoint = new Uri(endpoint) };
        if (Environment.GetEnvironmentVariable("DOCINTEL_TEST_EMBEDDINGS_MODEL") is { Length: > 0 } model)
        {
            options.Model = model;
        }

        var embedder = OpenAiTextEmbedder.Create(options);
        var cancellationToken = TestContext.Current.CancellationToken;
        var passages = await embedder.EmbedAsync([.. _set.Select(item => item.Passage)], cancellationToken);
        var questions = await embedder.EmbedAsync([.. _set.Select(item => item.Question)], cancellationToken);

        var ranks = questions.Select((question, index) => Rank(question, passages, index)).ToList();

        output.WriteLine($"{embedder.Model}, {passages[0].Length} dimensions: " +
            $"first {ranks.Count(rank => rank == 1)}, top 3 {ranks.Count(rank => rank <= 3)}, top {Top} {ranks.Count(rank => rank <= Top)} of {ranks.Count}");
        foreach (var (rank, index) in ranks.Select((rank, index) => (rank, index)).Where(item => item.rank > 1))
        {
            output.WriteLine($"rank {rank}: {_set[index].Question}");
        }

        Assert.Equal(30, ranks.Count);
        Assert.True(ranks.Count(rank => rank <= Top) >= RequiredHits, "Too few hits; see the test output.");
    }

    private static int Rank(ReadOnlyMemory<float> question, IReadOnlyList<ReadOnlyMemory<float>> passages, int expected)
    {
        var scores = passages.Select(passage => Similarity(question, passage)).ToList();
        return 1 + scores.Count(score => score > scores[expected]);
    }

    // The service returns vectors of length 1, so the dot product is the cosine similarity.
    private static float Similarity(ReadOnlyMemory<float> a, ReadOnlyMemory<float> b)
    {
        var sum = 0f;
        for (var i = 0; i < a.Length; i++)
        {
            sum += a.Span[i] * b.Span[i];
        }

        return sum;
    }

    // Groups of similar passages on purpose: several invoices, contracts and letters compete for each question.
    private static readonly (string Passage, string Question)[] _set =
    [
        // Invoices and bills
        ("Faktura VAT nr 114/2026. Sprzedawca: Hurtownia Papiernicza Kleks. Papier ksero A4, 40 ryz, toner czarny, 2 szt. Razem brutto 1 386,40 zł. Termin płatności: 14 dni, przelew.", "Ile wydaliśmy na materiały biurowe do drukowania?"),
        ("Faktura nr FV/08/231. Usługa: wymiana klocków i tarcz hamulcowych, geometria kół, pojazd Skoda Octavia. Robocizna 420 zł, części 910 zł. Zapłacono kartą.", "Kiedy naprawialiśmy samochód u mechanika?"),
        ("Rozliczenie za energię elektryczną za okres od 1 marca do 30 kwietnia. Zużycie 412 kWh, taryfa G11. Do zapłaty 398,17 zł. Nadpłata z poprzedniego okresu: 0,00 zł.", "Ile kosztował nas prąd wiosną?"),
        ("Rachunek za wodę i odprowadzanie ścieków. Wskazanie wodomierza: 318 m³, zużycie 11 m³. Należność 162,58 zł, płatna do 20 maja na konto wodociągów miejskich.", "Jaki był ostatni odczyt licznika w łazience i kuchni?"),
        ("Faktura za dostęp do internetu światłowodowego 600 Mb/s oraz wynajem routera, abonament za czerwiec. Kwota 79,99 zł zostanie pobrana automatycznie poleceniem zapłaty.", "Ile płacimy co miesiąc za łącze w domu?"),
        ("Faktura korygująca nr K/17 do faktury 114/2026. Przyczyna korekty: zwrot uszkodzonego towaru. Wartość zmniejszono o 214,00 zł, kwota zostanie oddana na rachunek nabywcy.", "Czy hurtownia odda pieniądze za wadliwą dostawę?"),
        ("Faktura zaliczkowa: 30% wartości zamówienia na meble kuchenne na wymiar, 5 400 zł. Pozostała część płatna po montażu, planowanym na drugą połowę września.", "Ile trzeba dopłacić stolarzowi, gdy skończy szafki?"),
        ("Rachunek z przychodni weterynaryjnej: szczepienie przeciw wściekliźnie, odrobaczenie, konsultacja. Pacjent: Burek, owczarek. Razem 245 zł.", "Kiedy nasz pies był u lekarza?"),
        ("Faktura za nocleg: hotel Bursztyn, Gdańsk, 3 doby, pokój dwuosobowy ze śniadaniem, 1 170 zł. Opłata miejscowa 12 zł. Pobyt 11-14 lipca.", "Gdzie spaliśmy podczas wyjazdu nad morze?"),
        ("Faktura za usługi księgowe za maj: prowadzenie księgi przychodów i rozchodów, rozliczenie dwóch pracowników, deklaracja JPK. Netto 650 zł, VAT 149,50 zł.", "Ile bierze osoba, która prowadzi nam podatki i kadry?"),

        // Contracts
        ("Umowa najmu lokalu mieszkalnego. Najemca wpłaca kaucję w wysokości dwóch miesięcznych czynszów. Kaucja podlega zwrotowi w ciągu miesiąca od opróżnienia lokalu, po potrąceniu należności.", "Kiedy odzyskam depozyt po wyprowadzce?"),
        ("Każda ze stron umowy najmu może ją wypowiedzieć z zachowaniem trzymiesięcznego okresu wypowiedzenia, na koniec miesiąca kalendarzowego, w formie pisemnej.", "Z jakim wyprzedzeniem trzeba zrezygnować z mieszkania?"),
        ("Najemca nie może trzymać w lokalu zwierząt ani podnajmować go osobom trzecim bez pisemnej zgody wynajmującego.", "Czy wolno mi mieć kota w wynajmowanym mieszkaniu?"),
        ("Umowa o pracę na czas nieokreślony. Stanowisko: specjalista do spraw logistyki. Wynagrodzenie zasadnicze 7 800 zł brutto miesięcznie, wypłacane do 10. dnia następnego miesiąca.", "Ile zarabia osoba zajmująca się transportem?"),
        ("Pracownik zobowiązuje się nie podejmować zatrudnienia u podmiotów konkurencyjnych przez 12 miesięcy od ustania stosunku pracy. W tym czasie otrzymuje odszkodowanie w wysokości 25% wynagrodzenia.", "Czy po odejściu z firmy mogę od razu iść do rywala z branży?"),
        ("Pracownikowi przysługuje 26 dni urlopu wypoczynkowego w roku. Niewykorzystany urlop należy wybrać do 30 września następnego roku.", "Do kiedy przepada zaległe wolne?"),
        ("Umowa o dzieło: wykonanie projektu graficznego logo i księgi znaku. Z chwilą zapłaty wynagrodzenia autorskie prawa majątkowe przechodzą na zamawiającego.", "Kto jest właścicielem znaku firmowego po opłaceniu grafika?"),
        ("Za każdy dzień opóźnienia w oddaniu robót budowlanych wykonawca zapłaci karę umowną w wysokości 0,2% wynagrodzenia, nie więcej niż 10% jego wartości.", "Co grozi ekipie remontowej, jeśli nie zdąży na czas?"),
        ("Umowa ubezpieczenia mieszkania obejmuje pożar, zalanie i kradzież z włamaniem. Suma ubezpieczenia 450 000 zł. Udział własny w każdej szkodzie wynosi 500 zł.", "Czy polisa pokryje straty, gdy sąsiad z góry zaleje sufit?"),
        ("Umowa kredytu hipotecznego: kwota 320 000 zł, 300 rat równych, oprocentowanie zmienne oparte na wskaźniku referencyjnym i marży 1,9%. Wcześniejsza spłata bez prowizji po trzech latach.", "Czy bank policzy opłatę, jeśli oddam pożyczkę na dom przed terminem?"),

        // Letters and official documents
        ("Wezwanie do zapłaty. Mimo upływu terminu nie odnotowaliśmy wpłaty 2 340 zł. Prosimy o uregulowanie zaległości w ciągu 7 dni; w przeciwnym razie sprawa trafi do sądu.", "Kto straszy nas procesem o dług?"),
        ("Decyzja w sprawie podatku od nieruchomości: ustala się zobowiązanie na rok 2026 w kwocie 684 zł, płatne w czterech ratach. Od decyzji służy odwołanie w ciągu 14 dni.", "Ile oddajemy gminie za dom i działkę?"),
        ("Zawiadomienie o zebraniu wspólnoty mieszkaniowej 18 marca o godzinie 18:00. W programie: remont dachu, wybór zarządu, stawka funduszu remontowego.", "Kiedy spotykają się mieszkańcy bloku?"),
        ("Reklamacja: pralka zakupiona 2 lutego nie odwirowuje i głośno hałasuje. Wnoszę o bezpłatną naprawę albo wymianę urządzenia na nowe.", "Jaki sprzęt domowy się zepsuł i co napisaliśmy do sklepu?"),
        ("Zaświadczenie lekarskie: pacjentka jest niezdolna do pracy od 3 do 17 października. Zalecenia: leżenie, kontrola po dwóch tygodniach.", "Jak długo trwało zwolnienie chorobowe?"),
        ("Wynik badania krwi: cholesterol całkowity 238 mg/dl, powyżej normy. Glukoza na czczo 91 mg/dl, w normie. Zalecana konsultacja z lekarzem rodzinnym.", "Czy mam za dużo tłuszczu we krwi?"),
        ("Szkoła podstawowa informuje, że wycieczka klasy 4b do Torunia odbędzie się 22 maja. Koszt 135 zł, zbiórka o 7:15 na parkingu. Dzieci zabierają drugie śniadanie i kurtkę.", "O której trzeba przyprowadzić dziecko przed wyjazdem do miasta pierników?"),
        ("Postanowienie sądu o stwierdzeniu nabycia spadku: spadek po zmarłej Helenie nabyły w częściach równych jej dzieci, Anna i Marek.", "Komu przypadł majątek po babci?"),
        ("Pełnomocnictwo: upoważniam brata do odbioru w moim imieniu korespondencji poleconej oraz paczek w urzędzie pocztowym, do odwołania.", "Kto może zabrać za mnie listy z poczty?"),
        ("Wypowiadam umowę o kartę na siłownię ze skutkiem na koniec miesiąca z powodu przeprowadzki do innego miasta. Proszę o potwierdzenie i zaprzestanie pobierania opłat.", "Dlaczego zrezygnowaliśmy z klubu fitness?"),
    ];
}

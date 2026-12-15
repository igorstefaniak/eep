# EEP — Witaj!

**Elektroniczna Ewidencja Przychodów** prowadzi ewidencję przychodów (ryczałt) i zapisuje ją
jako plik **JPK_EWP(4)** — XML zgodny ze schemą Ministerstwa Finansów.

Program nie wysyła pliku do urzędu. Zapisany XML wysyłasz sam, narzędziem, którym zwykle
wysyłasz pliki JPK.

Wybierz rozdział z lewej strony albo wpisz szukane słowo w polu nad spisem treści.

## Pierwsze kroki

1. Na zakładce **Dane** wpisz swoje dane i wybierz urząd skarbowy.
2. Na **Stronie głównej** dodaj wiersze ewidencji — po jednym na każdy przychód.
3. Kliknij **Zapisz XML**. Jeśli czegoś brakuje, program pokaże listę błędów.
4. Wyślij zapisany plik do urzędu.

# Strona główna

## Wstążka

| Przycisk | Co robi |
| --- | --- |
| **Nowy** | zaczyna pustą ewidencję |
| **Otwórz** | wczytuje plik JPK_EWP(4) z dysku |
| **Zapisz XML** | sprawdza dane i zapisuje plik |
| **Dodaj wiersz** | dopisuje wiersz na końcu tabeli i od razu go zaznacza |
| **Usuń wiersz** | usuwa zaznaczony wiersz |
| **Pomoc** (z prawej, także **F1**) | otwiera to okno |

**Nowy** i **Otwórz** pytają o zgodę, zanim zastąpią wiersze, w których coś już wpisano.

## Tabela ewidencji

Każdy wiersz to jeden przychód. Zaznacz komórkę i naciśnij `F2`, żeby ją edytować.

| Kolumna | Co wpisać |
| --- | --- |
| K_1 Lp. | numer porządkowy — program nadaje go sam |
| K_2 Data wpisu | wymagana; na start dzisiejsza data |
| K_3 Data uzyskania przychodu | wymagana; na start dzisiejsza data |
| K_4 Numer dowodu | wymagany, np. numer faktury lub rachunku |
| K_5 Numer KSeF | tylko dla faktur z Krajowego Systemu e-Faktur |
| K_6 Kod kraju | dwie litery, np. `PL`, `DE` — opcjonalnie |
| K_7 NIP kontrahenta | opcjonalnie |
| K_8 Kwota przychodu | wymagana, najwyżej 2 miejsca po przecinku, np. `1234,50` |
| K_9 Stawka | wybierana z listy; na start 3% |
| K_10 Uwagi | opcjonalnie |

Daty można wpisywać jako `RRRR-MM-DD` albo `DD.MM.RRRR`.

## Miesiące i sumy

Wiersze są pogrupowane po miesiącu z kolumny **K_3 Data uzyskania przychodu**. Nagłówek
miesiąca pokazuje jego nazwę, liczbę wierszy i **Sumę miesiąca** — w kolumnie kwot, tak jak
suma całości na dole tabeli. Strzałką przy nazwie miesiąca zwiniesz go albo rozwiniesz.

Zmiana daty przenosi wiersz do właściwego miesiąca, a sumy liczą się od razu. Wiersze bez
poprawnej daty trafiają do grupy **Bez daty przychodu**.

Pod tabelą widać liczbę wierszy i to, ile kwot trzeba jeszcze uzupełnić.

# Dane

## Moje dane

Dane podatnika:

- **Osoba fizyczna** — przełącznik. Osoba fizyczna podaje imię, nazwisko i datę urodzenia,
  inny podmiot — pełną nazwę.
- **NIP** — 10 cyfr. Program sprawdza cyfrę kontrolną, więc wychwyci literówkę. Wklejony NIP
  z kreskami lub przedrostkiem `PL` zostaje sprowadzony do samych cyfr.
- **E-mail** i **Telefon** — opcjonalnie.
- **Metoda kasowa PIT** — włącz, jeśli rozliczasz się metodą kasową.

## Dane urzędowe

- **Cel złożenia** — `1` po raz pierwszy, `2` korekta, `0` na żądanie.
- **Okres od / Okres do** — na start cały bieżący rok.
- **Urząd skarbowy** — wpisz miasto albo kod urzędu i wybierz urząd z listy.

# Zapis i błędy

**Zapisz XML** najpierw sprawdza całą ewidencję naraz. Jeśli coś jest nie tak, plik się nie
zapisuje, a okno z błędami mówi, gdzie ich szukać — na zakładce **Dane** albo w konkretnym
wierszu tabeli. Popraw je i zapisz ponownie.

Plik zapisuje się w kodowaniu UTF-8 bez znacznika BOM, tak jak wymaga tego Ministerstwo
Finansów.

# Wersja programu

Wersja wygląda tak: **26-1.0.a**.

| Część | Co znaczy |
| --- | --- |
| `26` | rok wydania — dwie ostatnie cyfry |
| `1` | numer wydania w tym roku — zmienia się, gdy program robi coś nowego |
| `0` | poprawki i drobiazgi w obrębie wydania |
| `a` | rewizja — litera `a`–`z`, kolejne wypuszczenie tej samej wersji |

We właściwościach pliku `EEP.exe` ta sama wersja wygląda jak **26.1.0.1**: Windows nie
przyjmuje litery, więc rewizja zamienia się na swój numer w alfabecie (`a` to 1, `b` to 2).

# O programie

Autor: **Igor Stefaniak**.

EEP jest na licencji MIT — każdy może go używać, zmieniać i rozpowszechniać. Kod źródłowy:
[github.com/igorstefaniak/eep](https://github.com/igorstefaniak/eep).

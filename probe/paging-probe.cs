#:project ../src/Bytex.Adapters.Binance/Bytex.Adapters.Binance.csproj
#:project ../src/Bytex.Adapters.Bybit/Bytex.Adapters.Bybit.csproj
#:project ../src/Bytex.Adapters.Okx/Bytex.Adapters.Okx.csproj
#:project ../src/Bytex.Adapters.Kucoin/Bytex.Adapters.Kucoin.csproj
#:project ../src/Bytex.Adapters.Kraken/Bytex.Adapters.Kraken.csproj
#:project ../src/Bytex.Adapters.Bitget/Bytex.Adapters.Bitget.csproj
#:project ../src/Bytex.Adapters.Gate/Bytex.Adapters.Gate.csproj
#:project ../src/Bytex.Adapters.Hyperliquid/Bytex.Adapters.Hyperliquid.csproj
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property NoWarn=IDE0011

// Multi-page history probe. The live suite asks each venue for 12 hourly bars (one page); this asks for windows
// several pages long, recent and old, and checks what a pager can get wrong: gaps, duplicates, order, and edges.
using System.Globalization;
using Bytex.Adapters.Binance;
using Bytex.Adapters.Bitget;
using Bytex.Adapters.Bybit;
using Bytex.Adapters.Gate;
using Bytex.Adapters.Hyperliquid;
using Bytex.Adapters.Kraken;
using Bytex.Adapters.Kucoin;
using Bytex.Adapters.Okx;
using Bytex.Core.Adapters;
using Bytex.Core.Model;
using Bytex.Core.Model.Data;
using Bytex.Core.Model.Instruments;

InstrumentProviderConfig all = new() { LoadAll = true, LogWarnings = false };
DateTimeOffset now = DateTimeOffset.UtcNow;
DateTimeOffset hourFloor = new(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);

// (family, interval minutes, bars wanted, window end)
var cases = new List<(string Family, int Minutes, int Bars, DateTimeOffset End)>();
foreach (string f in new[] { "binance-spot", "binance-usdm", "bybit-linear", "okx-swap", "kucoin-spot", "bitget-usdt", "gate-futures", "hyperliquid" })
{
    cases.Add((f, 1, 2600, hourFloor.AddHours(-2)));          // recent, several pages
    cases.Add((f, 1, 2600, hourFloor.AddDays(-45)));          // older, several pages
    cases.Add((f, 60, 1200, hourFloor.AddDays(-3)));          // hourly, several pages
}
cases.Add(("kraken-spot", 60, 600, hourFloor.AddHours(-2)));   // kraken spot serves the newest 720 only

Dictionary<string, (Instrument, Func<Instrument, CandleSeries, DateTimeOffset, DateTimeOffset, Task<IReadOnlyList<Bar>>>)> venues = new();

async Task<(Instrument, Func<Instrument, CandleSeries, DateTimeOffset, DateTimeOffset, Task<IReadOnlyList<Bar>>>)> Open(string family)
{
    if (venues.TryGetValue(family, out var v)) return v;
    using CancellationTokenSource cts = new(TimeSpan.FromMinutes(3));
    (Instrument, Func<Instrument, CandleSeries, DateTimeOffset, DateTimeOffset, Task<IReadOnlyList<Bar>>>) r;
    switch (family)
    {
        case "binance-spot": case "binance-usdm":
        {
            var type = family == "binance-spot" ? BinanceAccountType.Spot : BinanceAccountType.UsdMFutures;
            BinanceHttp http = new(new BinanceDataClientConfig { AccountType = type }, null);
            BinanceInstrumentProvider p = new(http, type, all, null); await p.LoadAllAsync(cts.Token);
            r = (Pick(p.GetAll(), "BTCUSDT"), (i, s, a, b) => BinanceHistory.FetchBarsAsync(http, i, s, a, b));
            break;
        }
        case "bybit-linear":
        {
            BybitHttp http = new(new BybitDataClientConfig { ProductType = BybitProductType.Linear }, null);
            BybitInstrumentProvider p = new(http, BybitProductType.Linear, all, null); await p.LoadAllAsync(cts.Token);
            r = (Pick(p.GetAll(), "BTCUSDT"), (i, s, a, b) => BybitHistory.FetchBarsAsync(http, i, s, a, b));
            break;
        }
        case "okx-swap":
        {
            OkxHttp http = new(new OkxDataClientConfig(), null);
            OkxInstrumentProvider p = new(http, OkxInstrumentType.Swap, all, null); await p.LoadAllAsync(cts.Token);
            r = (Pick(p.GetAll(), "BTC-USDT"), (i, s, a, b) => OkxHistory.FetchBarsAsync(http, i, s, a, b));
            break;
        }
        case "kucoin-spot":
        {
            KucoinHttp http = new(new KucoinDataClientConfig { ProductType = KucoinProductType.Spot });
            KucoinInstrumentProvider p = new(http, all, null); await p.LoadAllAsync(cts.Token);
            r = (Pick(p.GetAll(), "BTC-USDT"), (i, s, a, b) => KucoinHistory.FetchBarsAsync(http, i, s, a, b));
            break;
        }
        case "kraken-spot":
        {
            KrakenHttp http = new(new KrakenDataClientConfig());
            KrakenInstrumentProvider p = new(http, all, null); await p.LoadAllAsync(cts.Token);
            Instrument btc = p.GetAll().First(i => (i.BaseCurrency?.Code is "BTC" or "XBT") && i.QuoteCurrency.Code == "USD");
            r = (btc, (i, s, a, b) => KrakenHistory.FetchBarsAsync(http, i, s, a, b));
            break;
        }
        case "bitget-usdt":
        {
            BitgetHttp http = new(new BitgetDataClientConfig { ProductType = BitgetProductType.UsdtFutures });
            BitgetInstrumentProvider p = new(http, all, null); await p.LoadAllAsync(cts.Token);
            r = (Pick(p.GetAll(), "BTCUSDT"), (i, s, a, b) => BitgetHistory.FetchBarsAsync(http, i, s, a, b));
            break;
        }
        case "gate-futures":
        {
            GateHttp http = new(new GateDataClientConfig { ProductType = GateProductType.Futures });
            GateFuturesInstrumentProvider p = new(http, all, null); await p.LoadAllAsync(cts.Token);
            r = (Pick(p.GetAll(), "BTC_USDT"), (i, s, a, b) => GateHistory.FetchBarsAsync(http, i, s, a, b));
            break;
        }
        default:
        {
            HyperliquidHttp http = new(new HyperliquidDataClientConfig());
            HyperliquidInstrumentProvider p = new(http, all, null); await p.LoadAllAsync(cts.Token);
            r = (p.GetAll().First(i => i.BaseCurrency?.Code == "BTC" || i.RawSymbol.Value == "BTC"), (i, s, a, b) => HyperliquidHistory.FetchBarsAsync(http, i, s, a, b));
            break;
        }
    }
    venues[family] = r;
    return r;
}

static Instrument Pick(IReadOnlyList<Instrument> list, string raw) =>
    list.FirstOrDefault(i => i.RawSymbol.Value.Equals(raw, StringComparison.OrdinalIgnoreCase))
    ?? list.First(i => (i.BaseCurrency?.Code is "BTC" or "XBT") && i.QuoteCurrency.Code.StartsWith("USD", StringComparison.Ordinal));

static string T(long ns) => DateTimeOffset.FromUnixTimeMilliseconds(ns / 1_000_000).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

int problems = 0;
foreach (var c in cases)
{
    string label = $"{c.Family,-13} {c.Minutes,3}m x{c.Bars,-5} end {c.End:yyyy-MM-dd HH:mm}";
    try
    {
        var (instrument, fetch) = await Open(c.Family);
        var spec = c.Minutes == 60 ? new SamplingRule(1, SamplingMethod.Hour, PriceType.Last) : new SamplingRule(c.Minutes, SamplingMethod.Minute, PriceType.Last);
        CandleSeries series = new(instrument.Id, spec, CandleOrigin.Provider);
        DateTimeOffset start = c.End.AddMinutes(-(long)c.Minutes * c.Bars);
        IReadOnlyList<Bar> bars = await fetch(instrument, series, start, c.End);
        long step = (long)c.Minutes * 60_000_000_000L;
        var notes = new List<string>();
        int dups = 0, back = 0, gaps = 0; long missing = 0;
        for (int k = 1; k < bars.Count; k++)
        {
            long d = bars[k].EventTime.Value - bars[k - 1].EventTime.Value;
            if (d == 0) dups++;
            else if (d < 0) back++;
            else if (d != step) { gaps++; missing += d / step - 1; if (gaps <= 3) notes.Add($"gap {T(bars[k - 1].EventTime.Value)} -> {T(bars[k].EventTime.Value)}"); }
        }
        long expected = c.Bars; // bars whose close lies in (start, end] plus the one opening at end, per the window rule
        string first = bars.Count > 0 ? T(bars[0].EventTime.Value) : "-";
        string last = bars.Count > 0 ? T(bars[^1].EventTime.Value) : "-";
        bool bad = dups > 0 || back > 0 || bars.Count == 0;
        if (bad) problems++;
        Console.WriteLine($"{(bad ? "PROBLEM" : "ok     ")} {label} {instrument.RawSymbol.Value,-10} got {bars.Count,5} (asked ~{expected}) closes {first} .. {last} dups {dups} backwards {back} gaps {gaps} (missing {missing}) {string.Join("; ", notes)}");
    }
    catch (Exception e)
    {
        problems++;
        Console.WriteLine($"ERROR   {label} {e.GetType().Name}: {e.Message.Split('\n')[0]}");
    }
}
Console.WriteLine($"done: {cases.Count} windows, {problems} with problems (UTC now {now:yyyy-MM-dd HH:mm})");

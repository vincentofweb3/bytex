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
#:property NoWarn=IDE0011;IDE0055;IDE0008;IDE0007;CS8321

// Funding-history probe: the BTC perpetual on every venue, a recent multi-page window and an older one. Checks order,
// duplicates, spacing, and puts every venue's rate on one scale (per 8 hours, as a fraction) so a unit mistake -
// percent for fraction, hourly for 8-hourly - stands out next to the others.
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
using Bytex.Core.Model.Identifiers;
using Bytex.Core.Model.Instruments;

InstrumentProviderConfig all = new() { LoadAll = true, LogWarnings = false };
DateTimeOffset now = DateTimeOffset.UtcNow;
DateTimeOffset day = new(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
var windows = new[] { (Start: day.AddDays(-120), End: day.AddDays(-1)), (Start: day.AddDays(-400), End: day.AddDays(-300)) };

static Instrument Perp(IReadOnlyList<Instrument> list, params string[] raws) =>
    raws.Select(r => list.FirstOrDefault(i => i.RawSymbol.Value.Equals(r, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(i => i is not null)
    ?? list.First(i => i.InstrumentClass != InstrumentClass.Spot && (i.BaseCurrency?.Code is "BTC" or "XBT") && i.QuoteCurrency.Code.StartsWith("USD", StringComparison.Ordinal));

var families = new List<(string Name, Func<Task<(MarketKey Key, Func<DateTimeOffset, DateTimeOffset, Task<IReadOnlyList<FundingRateUpdate>>> Fetch)>> Open)>
{
    ("binance-usdm", async () => { var h = new BinanceHttp(new BinanceDataClientConfig { AccountType = BinanceAccountType.UsdMFutures }, null); var p = new BinanceInstrumentProvider(h, BinanceAccountType.UsdMFutures, all, null); await p.LoadAllAsync(default); var i = Perp(p.GetAll(), "BTCUSDT"); return (i.Id, (a, b) => BinanceHistory.FetchFundingRatesAsync(h, i.Id, a, b)); }),
    ("bybit-linear", async () => { var h = new BybitHttp(new BybitDataClientConfig { ProductType = BybitProductType.Linear }, null); var p = new BybitInstrumentProvider(h, BybitProductType.Linear, all, null); await p.LoadAllAsync(default); var i = Perp(p.GetAll(), "BTCUSDT"); return (i.Id, (a, b) => BybitHistory.FetchFundingRatesAsync(h, i.Id, a, b)); }),
    ("okx-swap", async () => { var h = new OkxHttp(new OkxDataClientConfig(), null); var p = new OkxInstrumentProvider(h, OkxInstrumentType.Swap, all, null); await p.LoadAllAsync(default); var i = Perp(p.GetAll(), "BTC-USDT-SWAP"); return (i.Id, (a, b) => OkxHistory.FetchFundingRatesAsync(h, i.Id, a, b)); }),
    ("bitget-usdt", async () => { var h = new BitgetHttp(new BitgetDataClientConfig { ProductType = BitgetProductType.UsdtFutures }); var p = new BitgetInstrumentProvider(h, all, null); await p.LoadAllAsync(default); var i = Perp(p.GetAll(), "BTCUSDT"); return (i.Id, (a, b) => BitgetHistory.FetchFundingRatesAsync(h, i.Id, a, b)); }),
    ("gate-futures", async () => { var h = new GateHttp(new GateDataClientConfig { ProductType = GateProductType.Futures }); var p = new GateFuturesInstrumentProvider(h, all, null); await p.LoadAllAsync(default); var i = Perp(p.GetAll(), "BTC_USDT"); return (i.Id, (a, b) => GateHistory.FetchFundingRatesAsync(h, i.Id, a, b)); }),
    ("kucoin-futures", async () => { var h = new KucoinHttp(new KucoinDataClientConfig { ProductType = KucoinProductType.Futures }); var p = new KucoinInstrumentProvider(h, all, null); await p.LoadAllAsync(default); var i = Perp(p.GetAll(), "XBTUSDTM"); return (i.Id, (a, b) => KucoinHistory.FetchFundingRatesAsync(h, i.Id, a, b)); }),
    ("kraken-futures", async () => { var h = new KrakenHttp(new KrakenDataClientConfig { ProductType = KrakenProductType.Futures }); var p = new KrakenInstrumentProvider(h, all, null); await p.LoadAllAsync(default); var i = Perp(p.GetAll(), "PF_XBTUSD"); return (i.Id, (a, b) => KrakenHistory.FetchFundingRatesAsync(h, i.Id, a, b)); }),
    ("hyperliquid", async () => { var h = new HyperliquidHttp(new HyperliquidDataClientConfig()); var p = new HyperliquidInstrumentProvider(h, all, null); await p.LoadAllAsync(default); var i = Perp(p.GetAll(), "BTC"); return (i.Id, (a, b) => HyperliquidHistory.FetchFundingRatesAsync(h, i.Id, a, b)); }),
};

static string T(long ns) => DateTimeOffset.FromUnixTimeMilliseconds(ns / 1_000_000).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
static string Pct(decimal fraction) => (fraction * 100m).ToString("0.00000", CultureInfo.InvariantCulture) + "%";

foreach (var f in families)
{
    try
    {
        var (key, fetch) = await f.Open();
        foreach (var w in windows)
        {
            try
            {
                IReadOnlyList<FundingRateUpdate> rows = await fetch(w.Start, w.End);
                int dups = 0, back = 0; var steps = new List<long>();
                for (int k = 1; k < rows.Count; k++)
                {
                    long d = rows[k].EventTime.Value - rows[k - 1].EventTime.Value;
                    if (d == 0) dups++; else if (d < 0) back++; else steps.Add(d);
                }
                steps.Sort();
                long typical = steps.Count > 0 ? steps[steps.Count / 2] : 0;
                int gaps = steps.Count(s => typical > 0 && s > typical * 3 / 2);
                double hours = typical / 3.6e12;
                decimal mean = rows.Count > 0 ? rows.Average(r => r.Rate) : 0m;
                decimal per8h = hours > 0 ? mean * (decimal)(8.0 / hours) : 0m;
                decimal maxAbs = rows.Count > 0 ? rows.Max(r => Math.Abs(r.Rate)) : 0m;
                int outOfWindow = rows.Count(r => r.EventTime.Value < w.Start.ToUnixTimeMilliseconds() * 1_000_000L || r.EventTime.Value > w.End.ToUnixTimeMilliseconds() * 1_000_000L);
                string span = rows.Count > 0 ? $"{T(rows[0].EventTime.Value)} .. {T(rows[^1].EventTime.Value)}" : "- .. -";
                Console.WriteLine($"{f.Name,-15} {key.Symbol.Value,-16} {w.Start:yyyy-MM-dd}..{w.End:yyyy-MM-dd} rows {rows.Count,5} span {span} every {hours,4:0.##}h dups {dups} back {back} gaps {gaps} outside {outOfWindow} mean {Pct(mean)} per8h {Pct(per8h)} max|r| {Pct(maxAbs)}");
            }
            catch (Exception e)
            {
                Console.WriteLine($"{f.Name,-15} {w.Start:yyyy-MM-dd}..{w.End:yyyy-MM-dd} ERROR {e.GetType().Name}: {e.Message.Split('\n')[0]}");
            }
        }
    }
    catch (Exception e)
    {
        Console.WriteLine($"{f.Name,-15} ERROR opening: {e.GetType().Name}: {e.Message.Split('\n')[0]}");
    }
}
Console.WriteLine($"done (UTC now {now:yyyy-MM-dd HH:mm})");

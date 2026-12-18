# Negative-funding squeeze: trial log (not submitted)

Rule: buy BTCUSDT-PERP (4h) when the funding rate turns negative (rising edge of rate < 0),
stop 2 ATR(14), exit after 18 bars, 1% risk. Controls use the same exits and risk with a timer entry.

| Run | Period | Net | PF | Max DD | Trades |
|---|---|---|---|---|---|
| Strategy | IS 2023-2024 | +26.14% | 1.87 | 6.70% | 66 |
| Timer every 66 bars (matched count) | IS | +6.21% | 1.20 | 8.35% | 66 |
| Timer every 2 bars (always long) | IS | +31.87% | 1.22 | 16.97% | 296 |
| Strategy | OOS 2025-01..2026-12 | -9.34% | 0.84 | 17.44% | 103 |
| Timer every 66 bars | OOS | +7.89% | 1.27 | 8.22% | 63 |
| Timer every 2 bars | OOS | -24.56% | 0.87 | 30.93% | 304 |

Verdict: the in-sample edge did not hold out of sample and lost to the timer control. Not submitted; no retuning on OOS data.

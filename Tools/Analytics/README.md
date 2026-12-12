# Analytické nástroje Resort Empire

Python skripty na spracovanie logov z `GameEventLogger` (súbory `resort-events-*.jsonl`). Počítajú herné metriky a generujú grafy vo formáte PNG.

## Požiadavky

- Python 3.9 alebo novší
- Knižnice z `requirements.txt`

```
pip install -r Tools/Analytics/requirements.txt
```

## Príprava dát

1. V hre exportuj logy (`GameEventLogger` → kontextové menu **Export analytics logs**, vo WebGL buildy sa súbor stiahne).
2. Súbory ulož do jedného priečinka. **Každý hráč má vlastný podpriečinok**, názov podpriečinka sa použije ako identifikátor hráča. Jeden hráč môže mať viac súborov (viac session).

```
data/
  hrac1/resort-events-20261210-160000.jsonl
  hrac1/resort-events-20261211-090000.jsonl
  hrac2/resort-events-20261210-170000.jsonl
```

Súbor priamo v koreňovom priečinku sa považuje za samostatného hráča podľa názvu súboru.

## Spustenie

```
python Tools/Analytics/analyze.py data -o analytics_output
```

- `data` je priečinok s logmi.
- `-o` je výstupný priečinok (predvolene `analytics_output`).

## Výstup

| Súbor | Obsah |
|---|---|
| `01_wave_duration.png` | priemerná dĺžka vlny podľa čísla vlny |
| `02_rating_distribution.png` | rozdelenie hodnotenia vĺn |
| `03_worker_moves.png` | najčastejšie presuny Worker-ov a presuny podľa hráča |
| `04_energy_usage.png` | využitie Energy (Speed Up) podľa vlny a potreby |
| `05_upgrades.png` | upgrady budov podľa budovy a vlny |
| `06_vip_visits.png` | reakcie na VIP ponuky a hviezdy dokončených návštev |
| `summary.json`, `summary.csv`, `report.txt` | vypočítané metriky |

## Metriky

- priemerné hodnotenie vlny (1 až 6, Perfect = 6) a priemerná spokojnosť
- priemerná dĺžka vlny (vlny s `partial_duration = true` sa do priemeru nezapočítavajú, boli prerušené)
- počet presunov Worker-ov celkom a na hráča
- využitá Energy a počet Speed Up
- počet upgradov a prijatých, odložených, odmietnutých a vypršaných VIP ponúk, priemerný počet hviezd VIP návštev
- počet detegovaných bottleneckov

## Testovacie dáta

`generate_sample_data.py` vytvorí syntetické logy v rovnakom formáte. Slúžia len na overenie skriptov, nie ako výsledky playtestu.

```
python Tools/Analytics/generate_sample_data.py -o sample_data --players 4
python Tools/Analytics/analyze.py sample_data -o analytics_output
```

## Formát logu

Jeden riadok JSON na udalosť. Polia: `event_type`, `timestamp_utc`, `session_id`, `wave_id`, `wave_number`, `state`, `session_elapsed_seconds`, `parameters` (pole dvojíc `key` a `value`, hodnoty sú reťazce).

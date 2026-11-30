#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
econ_plan_diversion.py — Impacto en la economía de semillas de las recompensas de la rama mejoras/plan-diversion
(Amazon Fill; nombre comercial: Tintalú). Decisión del dueño del 2026-11-29: «Simular y ajustar».

Reutiliza tools/econ_sim.py (escenario B canónico, sin tocarlo: su salida por defecto sigue idéntica a tools/out/econ_B.md)
y le suma, por subclase de Sim, lo que la rama añade:

  * Encargos de TiTino (LiveOps/DailyQuests.cs): 3 encargos al día de 30 semillas (el QuestRewardSeeds de la rama;
    se adoptó 20, D-071, que simula la variante «encargos20») y, con los 3 cobrados, la Bolsita: +1 Morpho o +3 Marea
    según la fecha (BonusBagReward; aquí, alternando por día). Encargo 0 =
    sellar 12/15 cuias o 20/30 vertidos (≈ 2 victorias o 3 intentos); encargo 1 = ganar 2/3 niveles (3 desde el 40);
    encargo 2 = jugar el Reto del río (desde el 10, la mitad de los días) o una victoria limpia (cualquier victoria).
    El jugador cobra cada encargo hecho con probabilidad p_claim [P] por perfil.
  * Artesanías (Economy/CraftCatalog.cs) como sumidero: 6 artículos de 2.500 a 6.000 (24.500 en total; los marcos de
    4.000 y 5.500 salieron el 2026-11-29). Al cerrar el día, compra el más barato que no tenga si le queda saldo para
    el artículo más una reserva de 2 Cuias de rescate (1.200) [P], con probabilidad p_craft [P].
  * «Bonus ×2» del Reto del río en fin de semana (retirado del cliente el 2026-11-29): +60 los sábados y domingos en que
    juega el Reto (variante «finde»), o además todos los días desde el nivel 100 (variante «finde+100»), como hacía
    DailyChallengeBonus.

Las decisiones nuevas usan su propio generador (semilla por corrida), así que la variante «canon» reproduce el canon de
econ_sim. Mide, por perfil: saldo e ingreso gratuito acumulado a D7 y D30 (si la corrida acaba antes, el valor final),
saldo final, compras de Artesanías, Cuias de rescate, bloqueos sin recursos, ratio de presión y USD del pagador ligero.

Uso:
  py -3.14 tools/econ_plan_diversion.py                    # 300 corridas por perfil, semilla 2026 → Markdown a stdout
  py -3.14 tools/econ_plan_diversion.py --runs 100 --out tools/out/econ_plan_diversion.md
"""

from __future__ import annotations

import argparse
import importlib.util
import os
import random
import sys

try:
    sys.stdout.reconfigure(encoding="utf-8")
except Exception:
    pass

_spec = importlib.util.spec_from_file_location(
    "econ_sim", os.path.join(os.path.dirname(os.path.abspath(__file__)), "econ_sim.py"))
m = importlib.util.module_from_spec(_spec)
sys.modules["econ_sim"] = m
_spec.loader.exec_module(m)

QUEST_COUNT = 3
CRAFT_PRICES = [2500, 3000, 3500, 4500, 5000, 6000]        # CraftCatalog.All, sin los marcos (2026-11-29)
CRAFT_RESERVE = 1200                                       # 2 Cuias de rescate a 600 [P]
SNAP_DAYS = (7, 30)

# [P] Probabilidad de cobrar un encargo hecho (abrir la Bitácora y tocar «Cobrar») y de comprar una Artesanía cuando
# alcanza el saldo, por perfil de econ_sim.
P_CLAIM = {"casual_sin_racha": 0.60, "medio_no_pagador": 0.85, "habil_con_racha": 0.95, "pagador_ligero": 0.85}
P_CRAFT = {"casual_sin_racha": 0.30, "medio_no_pagador": 0.50, "habil_con_racha": 0.60, "pagador_ligero": 0.50}


class PlanSim(m.Sim):
    def __init__(self, name, profile, econ, rng, extra_rng, opts):
        super().__init__(profile, econ, rng)
        self.name = name
        self.o = opts
        self.x = extra_rng
        self.wins_today = 0
        self.attempts_today = 0
        self.daily_today = False
        self.crafts_owned = 0
        self.crafts_days = []
        self.snaps = {}

    def free_income(self) -> float:
        return sum(v for k, v in self.income.items() if not k.startswith("iap:"))

    def start_day(self):
        before = self.income.get("reto_del_rio", 0.0)
        super().start_day()
        self.wins_today = 0
        self.attempts_today = 0
        self.daily_today = self.income.get("reto_del_rio", 0.0) > before
        if self.daily_today and self.o.get("x2"):
            weekend = self.day % 7 in (6, 0)          # día 1 = lunes [P]
            if weekend or (self.o["x2"] == "finde+100" and self.level >= 100):
                self.add_income("reto_x2_finde", self.e["daily_challenge_seeds"])

    def play_attempt(self):
        self.attempts_today += 1
        super().play_attempt()

    def on_win(self, tag, rescued=False):
        self.wins_today += 1
        super().on_win(tag, rescued)

    def end_day(self):
        super().end_day()
        o = self.o
        if o.get("quests"):
            lvl = self.level
            done = [
                self.wins_today >= 2 or self.attempts_today >= 3,
                self.wins_today >= (3 if lvl >= 40 else 2),
                self.daily_today if (lvl >= 10 and (self.day * 7919 >> 3) & 1 == 0) else self.wins_today >= 1,
            ]
            claimed = 0
            for d in done:
                if d and self.x.random() < P_CLAIM[self.name] * o.get("claim_scale", 1.0):
                    self.add_income("encargos", o.get("quest_seeds", 30))
                    claimed += 1
            if claimed == QUEST_COUNT and o.get("bag", True):
                if self.day % 2 == 0:
                    self.inv["hint"] += 1               # +1 Morpho
                else:
                    self.inv["undo"] += 1               # +3 Marea = 1 unidad «undo» del inventario de econ_sim
                self.purchases_bag = getattr(self, "purchases_bag", 0) + 1
        if o.get("crafts") and self.crafts_owned < len(CRAFT_PRICES):
            price = CRAFT_PRICES[self.crafts_owned]
            if self.balance >= price + CRAFT_RESERVE and self.x.random() < P_CRAFT[self.name]:
                self.add_spend("artesanias", price)
                self.crafts_owned += 1
                self.crafts_days.append(self.day)
        if self.day in SNAP_DAYS:
            self.snap()

    def snap(self):
        self.snaps[self.day] = dict(balance=self.balance, free=self.free_income(), usd=self.usd_spent,
                                    crafts=self.crafts_owned, rescues=self.rescues_used, blocked=self.blocked)

    def finish(self):
        for d in SNAP_DAYS:
            if d not in self.snaps:
                self.snap()                            # acabó el 500 antes de ese día: el valor final
                self.snaps[d] = self.snaps.pop(self.day)


VARIANTS = [
    ("canon", "Canon (econ_B): sin nada de la rama", {}),
    ("encargos", "+ Encargos 3 × 30 y Bolsita", dict(quests=True)),
    ("encargos20", "Encargos 3 × 20 y Bolsita", dict(quests=True, quest_seeds=20)),
    ("artesanias", "Solo Artesanías (sumidero)", dict(crafts=True)),
    ("encargos_artesanias", "+ Encargos y Artesanías (sumidero)", dict(quests=True, crafts=True)),
    ("encargos20_artesanias", "Encargos 3 × 20 + Artesanías", dict(quests=True, crafts=True, quest_seeds=20)),
    ("todo_finde", "Encargos + Artesanías + ×2 finde", dict(quests=True, crafts=True, x2="finde")),
    ("todo_finde100", "Encargos + Artesanías + ×2 finde y siempre desde el 100", dict(quests=True, crafts=True, x2="finde+100")),
    ("finde_solo", "Solo ×2 finde (sin Encargos ni Artesanías)", dict(x2="finde")),
]


# Lectura de la corrida de referencia (300 corridas, semilla 2026); si cambian los supuestos, se revisa a mano.
RECOMMENDATION = """### Lectura y recomendación (corrida de referencia: 300 corridas, semilla 2026)

1. **Encargos.** A 3 × 30 suman de +5 % (medio, hábil, pagador) a +12 % (casual) de ingreso gratuito a D30. Bajan los
   bloqueos del casual (69 % → 36 % de corridas), pero el pagador ligero gasta un 10 % menos (3,62 → 3,25 USD; el Puñado
   cae a la mitad): canibalizan IAP. A 3 × 20 la inflación queda en +4 % (+8 % el casual), el casual baja a 49 % y el
   pagador gasta 3,30 USD. **Recomendación: 20 semillas por encargo (60 al día)**, con la Bolsita como está (+1 Morpho o
   +3 Marea: stock, no semillas).
2. **Artesanías.** Con precios de 2.500 a 6.000 (24.500 los 6) absorben lo que sobra al medio y al hábil (−10.000 y −21.000
   de saldo a D30; el hábil compra los 6 antes de D30 y después no tiene nada más que comprar), y el casual apenas compra
   (≈ 1,4 en todo el juego), pero esa compra le cuesta: quien gasta 2.500 con poco margen se queda sin rescate y suben los
   bloqueos (casual 69 % → 89 % de corridas, medio 1 % → 29 %), y el pagador compra más (3,62 → 5,68 USD). Todo depende
   del supuesto [P] de reserva de 1.200; conviene medirlo con `spend_virtual_currency` (`item_name` = `craft`).
   **Recomendación: mantener los precios.** Más baratos no absorben más; el techo del hábil pide más catálogo (los marcos,
   cuando haya decisión), no precios más altos.
3. **×2 del Reto en fin de semana.** Solo, añade +0,7-1,1 % de ingreso a D30 (+120 a +385 de saldo): **cabría** en cifras,
   sobre todo con los Encargos a 20, que liberan 2-4 puntos. La variante «y siempre desde el 100» (la de
   DailyChallengeBonus) dobla ese efecto. Aun así contradice 06 §4.1 y 08 §9 lo reserva a la 1.1 con
   `ui_murky_bonus_enabled`: se queda fuera hasta que el dueño lo decida y se edite el GDD, y en ese caso solo en fin de
   semana.
4. El ratio de presión 101-500 sigue «bajo» en todas las variantes (6,4-7,1:1 frente a la banda 10-15:1, como en econ_B):
   ni los Encargos ni el ×2 lo mueven de forma apreciable, y las Artesanías no cambian el ingreso por victoria.
"""


def run_variant(opts, runs, seed):
    econ = m.make_econ("B")
    out = {}
    for name, prof in m.PROFILES.items():
        results, sims = [], []
        for i in range(runs):
            s = PlanSim(name, prof, econ, random.Random(seed * 1000 + i), random.Random(seed * 7919 + i), opts)
            results.append(s.run())
            s.finish()
            sims.append(s)
        agg = m.aggregate(results, econ)
        for d in SNAP_DAYS:
            for k in ("balance", "free", "usd", "crafts", "rescues", "blocked"):
                agg[f"d{d}_{k}"] = m.mean([s.snaps[d][k] for s in sims])
        agg["crafts_total"] = m.mean([s.crafts_owned for s in sims])
        agg["bags"] = m.mean([getattr(s, "purchases_bag", 0) for s in sims])
        out[name] = agg
    return econ, out


def f(x, nd=0):
    return m.fmt(float(x), nd)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--runs", type=int, default=300)
    ap.add_argument("--seed", type=int, default=2026)
    ap.add_argument("--out", type=str, default=None, help="escribe el Markdown en esta ruta (UTF-8, LF)")
    args = ap.parse_args()

    res = {key: run_variant(opts, args.runs, args.seed)[1] for key, _, opts in VARIANTS}
    names = list(m.PROFILES)
    labels = [m.PROFILES[n]["label"] for n in names]
    L = []
    L.append(f"# econ_plan_diversion — Amazon Fill / Tintalú — escenario B, {m.LEVELS} niveles, {args.runs} corridas por perfil, semilla {args.seed}")
    L.append("")
    L.append("Generado por `py -3.14 tools/econ_plan_diversion.py` sobre `tools/econ_sim.py` sin cambiarlo. Supuestos [P] en el "
             "docstring del script: cobro de encargos por perfil "
             + ", ".join(f"{m.PROFILES[n]['label']} {int(P_CLAIM[n] * 100)} %" for n in names)
             + "; compra de Artesanías con reserva de 1.200 y probabilidad diaria "
             + ", ".join(f"{int(P_CRAFT[n] * 100)} %" for n in names) + ".")
    L.append("")
    for key, label, _ in VARIANTS:
        o = res[key]
        L.append(f"## {label}")
        L.append("")
        L.append("| Métrica | " + " | ".join(labels) + " |")
        L.append("|---|" + "---|" * len(names))
        rows = [
            ("Saldo a D7", "d7_balance", 0), ("Ingreso gratuito acumulado a D7", "d7_free", 0),
            ("Saldo a D30", "d30_balance", 0), ("Ingreso gratuito acumulado a D30", "d30_free", 0),
            ("Artesanías compradas a D30", "d30_crafts", 2), ("Artesanías compradas (total)", "crafts_total", 2),
            ("Bolsitas cobradas (total)", "bags", 1),
            ("Días hasta el 500", "days", 1), ("Saldo final", "balance_end", 0),
            ("Cuias de rescate usadas", "rescues_used", 1), ("Bloqueos sin recursos", "blocked", 1),
            ("Corridas con ≥1 bloqueo (%)", "blocked_runs_pct", 0),
            ("USD a D30 (pagador)", "d30_usd", 2), ("USD total (pagador)", "usd_spent", 2),
        ]
        for lab, k, nd in rows:
            L.append(f"| {lab} | " + " | ".join(f(o[n][k], nd) for n in names) + " |")
        ratio = [o[n]["ratio"]["101-500"]["ratio"] for n in names if not m.PROFILES[n].get("payer")]
        L.append(f"| Ratio de presión 101-500, media de no pagadores (banda 10-15:1) | {f(m.mean(ratio), 1)}:1 |" + " |" * (len(names) - 1))
        if key != "canon":
            base = res["canon"]
            L.append(f"| Δ saldo a D30 frente al canon | " + " | ".join(
                f(o[n]["d30_balance"] - base[n]["d30_balance"], 0) for n in names) + " |")
            L.append(f"| Δ ingreso gratuito a D30 frente al canon (%) | " + " | ".join(
                f(100.0 * (o[n]["d30_free"] / base[n]["d30_free"] - 1.0), 1) for n in names) + " |")
        purchases = sorted({k for n in names for k in o[n]["purchases"]})
        if purchases:
            L.append(f"| Compras IAP del pagador ({', '.join(purchases)}) | " + " | ".join(
                ", ".join(f(o[n]["purchases"].get(k, 0), 2) for k in purchases) if m.PROFILES[n].get("payer") else "—"
                for n in names) + " |")
        L.append("")
    L.append("## Resumen")
    L.append("")
    L.append("| Variante | Δ ingreso gratuito a D30 (casual / medio / hábil / pagador) | Δ saldo a D30 medio | "
             "Casual con ≥1 bloqueo | Pagador: USD total | Pagador: Puñados (af_coins_2) |")
    L.append("|---|---|---|---|---|---|")
    base = res["canon"]
    for key, label, _ in VARIANTS:
        o = res[key]
        dfree = " / ".join(f(100.0 * (o[n]["d30_free"] / base[n]["d30_free"] - 1.0), 1) + " %" for n in names)
        L.append(f"| {label} | {dfree} | {f(o['medio_no_pagador']['d30_balance'] - base['medio_no_pagador']['d30_balance'], 0)} | "
                 f"{f(o['casual_sin_racha']['blocked_runs_pct'], 0)} % | {f(o['pagador_ligero']['usd_spent'], 2)} | "
                 f"{f(o['pagador_ligero']['purchases'].get('af_coins_2', 0), 2)} |")
    L.append("")
    L.append(RECOMMENDATION)
    text = "\n".join(L) + "\n"
    if args.out:
        with open(args.out, "w", encoding="utf-8", newline="\n") as fh:
            fh.write(text)
    else:
        sys.stdout.write(text)


if __name__ == "__main__":
    main()

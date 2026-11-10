"""Print every take of a choice page with numbers, so a page made without listening can still be checked.

Usage: describe_page.py <builder module name, e.g. build_new_sounds> [the builder's own arguments ...]
Per take: length, the share of the take that is sound (above a tenth of the peak), the centre of its brightness, peak.
A take that is mostly silence, or much shorter than its siblings, is worth a look before Yassine hears it.
"""
import importlib
import sys

import numpy as np

import build_choices as bc
from measure_steps import RATE, envelope

name = sys.argv[1]
sys.argv = [name + ".py"] + sys.argv[2:]
page = importlib.import_module(name).page()
for group, _, cards in page["groups"]:
    for i, card in enumerate(cards):
        for t in bc.takes(card, page):
            env = envelope(t)
            sounding = float(np.mean(env > env.max() * 0.1)) if env.max() > 0 else 0.0
            spectrum = np.abs(np.fft.rfft(t))
            centre = float(np.sum(np.fft.rfftfreq(len(t), 1 / RATE) * spectrum) / (np.sum(spectrum) + 1e-9))
            print(f"{group}{i} {card['name'][:22]:<22} {len(t) / RATE:5.2f}s sound {sounding:4.2f} centre {centre:6.0f} Hz peak {np.abs(t).max():.2f}")

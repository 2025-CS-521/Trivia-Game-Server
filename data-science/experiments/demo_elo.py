"""Experiment: how quickly do Elo ratings separate a strong player from a weak one?
Simulates 2-player matches where the strong player wins 70% of the time."""
import random

K = 32


def expected(a, b):
    return 1 / (1 + 10 ** ((b - a) / 400))


random.seed(1)
strong = weak = 1000.0
for n in range(1, 201):
    s = 1.0 if random.random() < 0.7 else 0.0
    e = expected(strong, weak)
    strong += K * (s - e)
    weak += K * ((1 - s) - (1 - e))
    if n in (10, 50, 100, 200):
        print(f"after {n:>3} games: strong={strong:7.1f} weak={weak:7.1f} diff={strong - weak:6.1f}")

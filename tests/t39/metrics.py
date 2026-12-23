"""T39 frame intervals in microseconds, nearest-rank p99."""
from math import ceil
from statistics import median


def nearest_sample(samples, event):
    def offset(row):
        return int(row['epoch_ms']) - int(event['epoch_ms'])
    nearest = min(samples, key=lambda row: abs(offset(row)))
    return nearest, offset(nearest)


def frames(intervals):
    ordered = sorted(intervals)
    n = len(ordered)
    return dict(count=n, fps=round(n * 1_000_000 / sum(ordered), 4),
                median_ms=median(ordered) / 1000, p99_ms=ordered[ceil(n * .99) - 1] / 1000,
                max_ms=ordered[-1] / 1000, slow=sum(t > 33330 for t in ordered))


def verdict(mode, seconds, days, laps, complete):
    """Eligibility for analysis only. Frame spikes and memory require review."""
    return mode == 'full' and seconds >= 1800 and days >= 3 and laps >= 2 and complete

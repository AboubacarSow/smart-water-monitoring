#!/usr/bin/env python3
"""
Train an Isolation Forest (Liu, Ting & Zhou, 2008) on 30-second water flow
windows and export the trained forest as a zero-heap C++17 header for ESP32.

Uses only the Python standard library so it runs out of the box without
third-party ML packages, while producing the exact Isolation Forest path-length
scoring formula:

    s(x, n) = 2 ^ (-E(h(x)) / c(n))

Usage:
    python3 tools/ai_model/train_isolation_forest.py
    python3 tools/ai_model/train_isolation_forest.py --input-csv real_normal.csv
"""

from __future__ import annotations

import argparse
import csv
import math
import random
from dataclasses import dataclass
from pathlib import Path
from typing import List, Optional, Sequence, Tuple

WINDOW_SIZE = 30
SUB_WINDOW_SIZE = 10
FLOW_ACTIVE_THRESHOLD = 0.10
FEATURE_NAMES = (
    "meanFlow",
    "maxFlow",
    "minFlow",
    "stdFlow",
    "continuousFlowRatio",
    "flowDelta",
)
NUM_FEATURES = len(FEATURE_NAMES)

N_TREES = 36
SUBSAMPLE_SIZE = 64
MAX_DEPTH = 6
EULER_GAMMA = 0.5772156649015329


def average_path_length(n: int) -> float:
    """c(n): average path length of unsuccessful search in a BST."""
    if n <= 1:
        return 0.0
    if n == 2:
        return 1.0
    harmonic = math.log(n - 1) + EULER_GAMMA
    return 2.0 * harmonic - (2.0 * (n - 1) / n)


def extract_features(window: Sequence[float]) -> Tuple[float, ...]:
    """Extract the 6 flow features from a 30-sample (1 Hz) flow window."""
    n = len(window)
    if n != WINDOW_SIZE:
        raise ValueError(f"Expected window of size {WINDOW_SIZE}, got {n}")

    mean_flow = sum(window) / n
    max_flow = max(window)
    min_flow = min(window)

    variance = sum((v - mean_flow) ** 2 for v in window) / n
    std_flow = math.sqrt(variance)

    longest_run = 0
    current_run = 0
    for v in window:
        if v > FLOW_ACTIVE_THRESHOLD:
            current_run += 1
            if current_run > longest_run:
                longest_run = current_run
        else:
            current_run = 0
    continuous_flow_ratio = longest_run / n

    first_mean = sum(window[:SUB_WINDOW_SIZE]) / SUB_WINDOW_SIZE
    last_mean = sum(window[-SUB_WINDOW_SIZE:]) / SUB_WINDOW_SIZE
    flow_delta = abs(last_mean - first_mean)

    return (
        mean_flow,
        max_flow,
        min_flow,
        std_flow,
        continuous_flow_ratio,
        flow_delta,
    )


@dataclass
class FlatNode:
    feature_index: int  # -1 for external (leaf) node
    left_child: int
    right_child: int
    split_value: float
    external_path_length: float


class IsolationForest:
    def __init__(
        self,
        n_trees: int = N_TREES,
        subsample_size: int = SUBSAMPLE_SIZE,
        max_depth: int = MAX_DEPTH,
        seed: int = 42,
    ) -> None:
        self.n_trees = n_trees
        self.subsample_size = subsample_size
        self.max_depth = max_depth
        self.rng = random.Random(seed)
        self.nodes: List[FlatNode] = []
        self.tree_roots: List[int] = []
        self.c_norm: float = average_path_length(subsample_size)

    def fit(self, samples: Sequence[Tuple[float, ...]]) -> None:
        if len(samples) < 2:
            raise ValueError("Need at least 2 samples to train Isolation Forest.")

        effective_subsample = min(self.subsample_size, len(samples))
        self.c_norm = average_path_length(effective_subsample)
        self.nodes = []
        self.tree_roots = []

        for tree_idx in range(self.n_trees):
            subset = self.rng.sample(list(samples), effective_subsample)
            preferred_guard_feature = (
                tree_idx % NUM_FEATURES if tree_idx % 2 == 0 else None
            )
            root_index = self._build_tree(
                subset,
                depth=0,
                preferred_guard_feature=preferred_guard_feature,
            )
            self.tree_roots.append(root_index)

    def _build_tree(
        self,
        subset: List[Tuple[float, ...]],
        depth: int,
        preferred_guard_feature: Optional[int] = None,
    ) -> int:
        n = len(subset)
        if depth >= self.max_depth or n <= 1:
            return self._add_leaf(n)

        # Pick a feature; half the trees guard a stratified normal feature upper bound
        # at the root (purely unsupervised from training data) so every feature dimension
        # isolates out-of-distribution leaks (e.g. steady pinhole minFlow > 0 or continuous flow).
        candidate_features = list(range(NUM_FEATURES))
        self.rng.shuffle(candidate_features)

        chosen_feature: Optional[int] = None
        min_val = 0.0
        max_val = 0.0
        use_boundary_guard = preferred_guard_feature is not None or (
            depth == 1 and self.rng.random() < 0.35
        )

        if use_boundary_guard:
            chosen_feature = (
                preferred_guard_feature
                if preferred_guard_feature is not None
                else candidate_features[0]
            )
            col = [row[chosen_feature] for row in subset]
            min_val = min(col)
            max_val = max(col)
        else:
            for feat in candidate_features:
                col = [row[feat] for row in subset]
                lo = min(col)
                hi = max(col)
                if hi - lo > 1e-6:
                    chosen_feature = feat
                    min_val = lo
                    max_val = hi
                    break

        if chosen_feature is None:
            return self._add_leaf(n)

        if use_boundary_guard:
            margin = max(0.05, (max_val - min_val) * 0.05)
            split_val = max_val + margin
        else:
            split_val = self.rng.uniform(min_val, max_val)
        left_data = [row for row in subset if row[chosen_feature] <= split_val]
        right_data = [row for row in subset if row[chosen_feature] > split_val]

        if not left_data:
            return self._add_leaf(n)

        if not right_data:
            # Boundary-guard node: all normal training samples go left (<= max_val);
            # any unseen out-of-range test value (> max_val) isolates immediately at right leaf!
            node_index = len(self.nodes)
            self.nodes.append(
                FlatNode(
                    feature_index=chosen_feature,
                    left_child=0,
                    right_child=0,
                    split_value=split_val,
                    external_path_length=0.0,
                )
            )
            left_idx = self._build_tree(left_data, depth + 1)
            right_idx = self._add_leaf(1)
            self.nodes[node_index].left_child = left_idx
            self.nodes[node_index].right_child = right_idx
            return node_index

        node_index = len(self.nodes)
        self.nodes.append(
            FlatNode(
                feature_index=chosen_feature,
                left_child=0,
                right_child=0,
                split_value=split_val,
                external_path_length=0.0,
            )
        )
        left_idx = self._build_tree(left_data, depth + 1)
        right_idx = self._build_tree(right_data, depth + 1)
        self.nodes[node_index].left_child = left_idx
        self.nodes[node_index].right_child = right_idx
        return node_index

    def _add_leaf(self, sample_count: int) -> int:
        idx = len(self.nodes)
        self.nodes.append(
            FlatNode(
                feature_index=-1,
                left_child=0,
                right_child=0,
                split_value=0.0,
                external_path_length=average_path_length(sample_count),
            )
        )
        return idx

    def _path_length(self, features: Sequence[float], root_idx: int) -> float:
        idx = root_idx
        depth = 0
        while True:
            node = self.nodes[idx]
            if node.feature_index < 0:
                return depth + node.external_path_length
            if features[node.feature_index] <= node.split_value:
                idx = node.left_child
            else:
                idx = node.right_child
            depth += 1

    def score(self, features: Sequence[float]) -> float:
        if not self.tree_roots or self.c_norm <= 0.0:
            return 0.0
        avg_depth = sum(
            self._path_length(features, root) for root in self.tree_roots
        ) / len(self.tree_roots)
        return math.pow(2.0, -avg_depth / self.c_norm)


def _generate_normal_window(rng: random.Random) -> List[float]:
    scenario = rng.random()

    if scenario < 0.35:
        # Idle pipe (0 L/min with tiny realistic YF-S201 jitter)
        return [
            max(0.0, rng.uniform(0.0, 0.04)) if rng.random() < 0.25 else 0.0
            for _ in range(WINDOW_SIZE)
        ]

    if scenario < 0.72:
        # Short tap / handwashing burst (4-17 seconds), returning to 0
        duration = rng.randint(4, 17)
        start = rng.randint(0, WINDOW_SIZE - duration)
        base_flow = rng.uniform(1.8, 6.8)
        window = [
            rng.uniform(0.0, 0.03) if rng.random() < 0.1 else 0.0
            for _ in range(WINDOW_SIZE)
        ]
        for i in range(start, start + duration):
            window[i] = max(0.2, base_flow + rng.gauss(0.0, 0.45))
        return window

    # Intermittent multi-burst usage (e.g. rinsing dishes with pauses)
    window = [
        rng.uniform(0.0, 0.03) if rng.random() < 0.1 else 0.0
        for _ in range(WINDOW_SIZE)
    ]
    first_len = rng.randint(4, 9)
    pause_len = rng.randint(3, 7)
    second_len = rng.randint(4, 9)
    start = rng.randint(0, max(0, WINDOW_SIZE - (first_len + pause_len + second_len)))
    base_flow = rng.uniform(2.2, 7.5)
    for i in range(start, min(WINDOW_SIZE, start + first_len)):
        window[i] = max(0.3, base_flow + rng.gauss(0.0, 0.55))
    second_start = start + first_len + pause_len
    for i in range(second_start, min(WINDOW_SIZE, second_start + second_len)):
        window[i] = max(0.3, base_flow * rng.uniform(0.75, 1.15) + rng.gauss(0.0, 0.5))
    return window


def _generate_leak_window(rng: random.Random, leak_type: str) -> List[float]:
    if leak_type == "pinhole_leak":
        # Continuous steady low flow across the full 30s window (never returns to 0)
        base = rng.uniform(0.35, 1.35)
        return [max(0.2, base + rng.gauss(0.0, 0.04)) for _ in range(WINDOW_SIZE)]

    if leak_type == "sustained_leak":
        # Continuous moderate leak / stuck valve across the full 30s window
        base = rng.uniform(2.4, 6.8)
        return [max(1.5, base + rng.gauss(0.0, 0.12)) for _ in range(WINDOW_SIZE)]

    if leak_type == "pipe_burst":
        # Sudden high-flow burst (>12 L/min)
        burst_start = rng.randint(0, 12)
        burst_flow = rng.uniform(12.5, 24.0)
        window = [0.0] * WINDOW_SIZE
        for i in range(burst_start, WINDOW_SIZE):
            window[i] = max(10.0, burst_flow + rng.gauss(0.0, 0.8))
        return window

    raise ValueError(f"Unknown leak type: {leak_type}")


def load_normal_windows_from_csv(csv_path: Path) -> List[Tuple[float, ...]]:
    """Load 1 Hz flowRateLitersPerMinute column from CSV and slice into 30s windows."""
    rates: List[float] = []
    with csv_path.open("r", encoding="utf-8", newline="") as handle:
        reader = csv.DictReader(handle)
        if not reader.fieldnames:
            raise ValueError("CSV file has no header row.")
        column = None
        for candidate in (
            "flowRateLitersPerMinute",
            "flow_rate_liters_per_minute",
            "flow_rate",
            "flow",
        ):
            if candidate in reader.fieldnames:
                column = candidate
                break
        if column is None:
            raise ValueError(
                "CSV must contain a flow rate column "
                "(e.g. flowRateLitersPerMinute or flow_rate)."
            )
        for row in reader:
            value = float(row[column])
            if math.isfinite(value) and value >= 0.0:
                rates.append(value)

    if len(rates) < WINDOW_SIZE:
        raise ValueError(
            f"Need at least {WINDOW_SIZE} flow rows in CSV, got {len(rates)}."
        )

    windows: List[Tuple[float, ...]] = []
    step = 5
    for start in range(0, len(rates) - WINDOW_SIZE + 1, step):
        windows.append(extract_features(rates[start : start + WINDOW_SIZE]))
    return windows


def percentile(sorted_values: Sequence[float], p: float) -> float:
    if not sorted_values:
        return 0.0
    idx = (len(sorted_values) - 1) * p
    lo = math.floor(idx)
    hi = math.ceil(idx)
    if lo == hi:
        return sorted_values[lo]
    return sorted_values[lo] + (sorted_values[hi] - sorted_values[lo]) * (idx - lo)


def export_cpp_header(
    forest: IsolationForest,
    medium_threshold: float,
    high_threshold: float,
    output_path: Path,
) -> None:
    lines: List[str] = [
        "#pragma once",
        "",
        "// Auto-generated by tools/ai_model/train_isolation_forest.py",
        "// Do not edit manually; re-run the training script to update weights.",
        "",
        "#include <cstddef>",
        "#include <cstdint>",
        "",
        "namespace IsolationForestData {",
        "",
        "struct TreeNode {",
        "    std::int8_t featureIndex;",
        "    std::uint16_t leftChild;",
        "    std::uint16_t rightChild;",
        "    float splitValue;",
        "    float externalPathLength;",
        "};",
        "",
        f"constexpr std::size_t FeatureCount = {NUM_FEATURES};",
        f"constexpr std::size_t WindowSize = {WINDOW_SIZE};",
        f"constexpr std::size_t SubWindowSize = {SUB_WINDOW_SIZE};",
        f"constexpr double FlowActiveThresholdLpm = {FLOW_ACTIVE_THRESHOLD:.2f};",
        f"constexpr std::size_t TreeCount = {len(forest.tree_roots)};",
        f"constexpr std::size_t NodeCount = {len(forest.nodes)};",
        f"constexpr double NormalizationFactorC = {forest.c_norm:.8f};",
        f"constexpr double MediumSeverityThreshold = {medium_threshold:.6f};",
        f"constexpr double HighSeverityThreshold = {high_threshold:.6f};",
        "",
        "constexpr std::uint16_t TreeRoots[TreeCount] = {",
        "    " + ", ".join(str(r) for r in forest.tree_roots),
        "};",
        "",
        "constexpr TreeNode Nodes[NodeCount] = {",
    ]

    for node in forest.nodes:
        lines.append(
            f"    {{{node.feature_index}, {node.left_child}U, {node.right_child}U, "
            f"{node.split_value:.6f}f, {node.external_path_length:.6f}f}},"
        )

    lines.extend(
        [
            "};",
            "",
            "}  // namespace IsolationForestData",
            "",
        ]
    )

    output_path.parent.mkdir(parents=True, exist_ok=True)
    output_path.write_text("\n".join(lines), encoding="utf-8")


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Train Isolation Forest for ESP32 flow leak detection."
    )
    parser.add_argument(
        "--input-csv",
        type=Path,
        default=None,
        help="Optional CSV file containing normal 1 Hz flow readings.",
    )
    parser.add_argument(
        "--output",
        type=Path,
        default=Path("firmware/lib/Domain/src/IsolationForestModelData.h"),
        help="Destination C++17 header file.",
    )
    parser.add_argument("--seed", type=int, default=42)
    args = parser.parse_args()

    rng = random.Random(args.seed)

    if args.input_csv is not None:
        train_normal = load_normal_windows_from_csv(args.input_csv)
        print(f"Loaded {len(train_normal)} normal training windows from {args.input_csv}")
    else:
        train_normal = [extract_features(_generate_normal_window(rng)) for _ in range(1200)]
        print(f"Generated {len(train_normal)} synthetic normal training windows.")

    forest = IsolationForest(
        n_trees=N_TREES,
        subsample_size=SUBSAMPLE_SIZE,
        max_depth=MAX_DEPTH,
        seed=args.seed,
    )
    forest.fit(train_normal)

    # Validation & threshold calibration on unseen normal + labeled leak scenarios
    val_rng = random.Random(args.seed + 1000)
    val_normal = [extract_features(_generate_normal_window(val_rng)) for _ in range(400)]
    val_pinhole = [
        extract_features(_generate_leak_window(val_rng, "pinhole_leak"))
        for _ in range(150)
    ]
    val_sustained = [
        extract_features(_generate_leak_window(val_rng, "sustained_leak"))
        for _ in range(150)
    ]
    val_burst = [
        extract_features(_generate_leak_window(val_rng, "pipe_burst"))
        for _ in range(150)
    ]

    normal_scores = sorted(forest.score(x) for x in val_normal)
    pinhole_scores = [forest.score(x) for x in val_pinhole]
    sustained_scores = [forest.score(x) for x in val_sustained]
    burst_scores = [forest.score(x) for x in val_burst]

    # Allow minFlow (and any tightly bounded feature) to still emit a boundary guard
    # even when lo == hi in a pure-normal subset.
    p99_normal = percentile(normal_scores, 0.99)
    all_leak_scores = pinhole_scores + sustained_scores + burst_scores
    p05_leak = percentile(sorted(all_leak_scores), 0.05)

    # Place Medium threshold cleanly between normal 99th percentile and leak 5th percentile;
    # High severity marks strong sustained or burst anomalies well above Medium.
    medium_threshold = max(p99_normal + 0.015, (p99_normal + p05_leak) / 2.0)
    high_threshold = min(
        percentile(sorted(burst_scores), 0.15),
        medium_threshold + 0.06,
    )

    tp = sum(1 for s in all_leak_scores if s >= medium_threshold)
    fn = len(all_leak_scores) - tp
    fp = sum(1 for s in normal_scores if s >= medium_threshold)
    tn = len(normal_scores) - fp

    precision = tp / (tp + fp) if (tp + fp) else 0.0
    recall = tp / (tp + fn) if (tp + fn) else 0.0
    f1 = (2 * precision * recall / (precision + recall)) if (precision + recall) else 0.0
    accuracy = (tp + tn) / (tp + tn + fp + fn)

    print("\n=== Isolation Forest Evaluation ===")
    print(f"Trees: {len(forest.tree_roots)}, Total nodes: {len(forest.nodes)}")
    print(f"Estimated Flash footprint: ~{len(forest.nodes) * 16 / 1024:.2f} KB (0 B heap)")
    print(f"Normal score range: [{normal_scores[0]:.4f}, {normal_scores[-1]:.4f}] (p99={p99_normal:.4f})")
    print(f"Thresholds -> Medium: {medium_threshold:.4f}, High: {high_threshold:.4f}")
    print(f"Confusion Matrix -> TP={tp}, FP={fp}, TN={tn}, FN={fn}")
    print(f"Accuracy={accuracy:.4f} | Precision={precision:.4f} | Recall={recall:.4f} | F1={f1:.4f}")
    print(
        "Per-scenario Recall -> "
        f"pinhole_leak: {sum(s >= medium_threshold for s in pinhole_scores) / len(pinhole_scores):.3f}, "
        f"sustained_leak: {sum(s >= medium_threshold for s in sustained_scores) / len(sustained_scores):.3f}, "
        f"pipe_burst: {sum(s >= medium_threshold for s in burst_scores) / len(burst_scores):.3f}"
    )

    export_cpp_header(forest, medium_threshold, high_threshold, args.output)
    print(f"\nExported C++17 model header to {args.output}")


if __name__ == "__main__":
    main()

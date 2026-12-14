# Phase 8 local AI benchmark

**Host:** NVIDIA RTX 3050 Laptop, 6,144 MiB VRAM; 11.71 GiB RAM.
**Model:** `qwen3-vl:2b-instruct-q4_K_M`; digest `afc393e3572c07db0bc84aa460d928a16c75f3fbb9ca9e0dccc4fbd2dafb573e`; Ollama 0.40.22.

| Measurement | Observed | Qualification |
|---|---:|---|
| Cold standalone inference | 183.13 s | One reported cold call. |
| Warm standalone inference | 9.51 s | One reported warm call. |
| Warm application inference | 3.806 s | One scan persisted in the earlier fixture. |
| v9 application scan | 14.016 s | One real-image rerun. |
| Model GPU residency | ~2,002 MiB | Reported during model load. |
| Total GPU usage | ~3,352 MiB | Earlier loaded observation. |
| Free RAM | 1.60 GiB during a prior active-stack observation | Not a controlled peak-memory measurement. |

The application permits one active inference, rejects overload without queueing, bounds image/model output sizes and uses a 240-second timeout. No repeated-load distribution, peak RAM trace, timeout-rate estimate or throughput benchmark was collected. Do not infer reliability from these samples. **Local demonstration: CONDITIONAL GO. Public workload: NO-GO.**

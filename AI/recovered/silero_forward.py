"""Recovered forward pass of the faster-whisper Silero VAD adapter."""
import numpy as np


def forward(self, audio, num_samples=512, context_size_samples=64):
    assert audio.ndim == 1, "Input should be a 1D array"
    assert audio.shape[0] % num_samples == 0, "Input size should be a multiple of num_samples"
    h = np.zeros((1, 1, 128), dtype="float32")
    c = np.zeros((1, 1, 128), dtype="float32")
    context = np.zeros((1, context_size_samples), dtype="float32")
    batched_audio = audio.reshape(-1, num_samples)
    context = batched_audio[..., -context_size_samples:]
    context[-1] = 0
    context = np.roll(context, 1, 0)
    batched_audio = np.concatenate([context, batched_audio], 1)
    batched_audio = batched_audio.reshape(-1, num_samples + context_size_samples)
    encoder_batch_size = 10000
    num_segments = batched_audio.shape[0]
    outputs = []
    for i in range(0, num_segments, encoder_batch_size):
        output, h, c = self.session.run(
            None, {"input": batched_audio[i:i + encoder_batch_size], "h": h, "c": c})
        outputs.append(output)
    out = np.concatenate(outputs, axis=0)
    return out

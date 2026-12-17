def save(self, audio, output_path):
    """Save audio waveform to a file."""
    import soundfile as sf
    sf.write(str(output_path), audio, self.sample_rate)

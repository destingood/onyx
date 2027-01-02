let contexte: AudioContext | null = null;

/** Deux notes brèves, calculées : aucun fichier à charger. Coupé par défaut, jamais pendant une partie. */
export function tinte() {
  try {
    contexte ??= new AudioContext();
    const debut = contexte.currentTime;
    for (const [i, hz] of [659, 988].entries()) {
      const note = contexte.createOscillator();
      const volume = contexte.createGain();
      const t0 = debut + i * 0.09;
      note.frequency.value = hz;
      volume.gain.setValueAtTime(0, t0);
      volume.gain.linearRampToValueAtTime(0.06, t0 + 0.01);
      volume.gain.exponentialRampToValueAtTime(0.0001, t0 + 0.22);
      note.connect(volume).connect(contexte.destination);
      note.start(t0);
      note.stop(t0 + 0.24);
    }
  } catch {
    // Pas de sortie son : l'état se voit, il n'a pas besoin de s'entendre.
  }
}

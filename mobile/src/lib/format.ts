// Ekranda sayıları Türkçe ve okunaklı göstermek için yardımcılar.

/** 850 → "850 m", 6240 → "6,24 km" */
export function formatDistance(meters: number) {
  if (meters < 1000) return `${Math.round(meters)} m`;
  return `${(meters / 1000).toFixed(2).replace('.', ',')} km`;
}

/**
 * 340 → "340 m". İrtifası bilinmeyen rotalarda (ör. OpenStreetMap'ten gelenler) "0 m" yazmak
 * "dümdüz" gibi anlaşılır, oysa bilmiyoruz: o yüzden "—".
 */
export function formatElevation(trail: { elevationGainMeters: number; hasElevation: boolean }) {
  return trail.hasElevation ? `${Math.round(trail.elevationGainMeters)} m` : '—';
}

/** 75 → "1 sa 15 dk", 40 → "40 dk" */
export function formatMinutes(minutes: number) {
  const h = Math.floor(minutes / 60);
  const m = Math.round(minutes % 60);
  return h > 0 ? (m > 0 ? `${h} sa ${m} dk` : `${h} sa`) : `${m} dk`;
}

/** 4805 → "1:20:05", 125 → "2:05" */
export function formatDuration(totalSeconds: number) {
  const h = Math.floor(totalSeconds / 3600);
  const m = Math.floor((totalSeconds % 3600) / 60);
  const s = totalSeconds % 60;
  const pad = (n: number) => String(n).padStart(2, '0');
  return h > 0 ? `${h}:${pad(m)}:${pad(s)}` : `${m}:${pad(s)}`;
}

/** 850_000 → "0,8 MB", 12_400_000 → "12 MB" */
export function formatBytes(bytes: number) {
  const mb = bytes / 1_000_000;
  if (mb < 10) return `${mb.toFixed(1).replace('.', ',')} MB`;
  return `${Math.round(mb)} MB`;
}

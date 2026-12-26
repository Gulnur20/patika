// Tahmini süreyi kişiye göre düzeltme. Hiçbir şey import etmiyor: Node ile test ediliyor (personalTime.test.mjs).

/** Sunucudan gelen katsayı: 1,2 = ortalamadan %20 yavaş. Yeterli yürüyüş yoksa null. */
export type PersonalPace = { factor: number | null; walkCount: number };

/** Kişisel süre (dakika); katsayı yoksa null. Yanlış kesinlik vermesin diye 5 dakikaya yuvarlanır (30 dk'dan sonra). */
export function personalMinutes(estimatedMinutes: number, factor: number | null): number | null {
  if (factor == null) return null;
  const minutes = estimatedMinutes * factor;
  return minutes < 30 ? Math.max(1, Math.round(minutes)) : Math.round(minutes / 5) * 5;
}

/** Hava karartı uyarısı için temkinli süre: hızlı yürüyen biri de yolda oyalanabilir, uzun olanı alınır. */
export function cautiousMinutes(estimatedMinutes: number, factor: number | null): number {
  return Math.max(estimatedMinutes, personalMinutes(estimatedMinutes, factor) ?? 0);
}

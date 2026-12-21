// Kişisel rekor mesajları: "Bu rotayı 3. kez yürüdün · Geçen seferden 6 dk hızlısın · En iyi süren!".
// Saf fonksiyon (uygulamanın geri kalanını import etmez): Node'un test aracıyla test ediliyor.

/** Sunucunun cevabı (GET /api/trails/{id}/record). */
export type TrailRecord = {
  attempts: number; // bu yürüyüş dahil, aynı rotadaki yürüyüş sayısı
  rank: number; // süreye göre sırası, 1 = en hızlı
  isBest: boolean; // daha önce de yürünmüş ve bu sefer en hızlı
  previous: RecordWalk | null; // bundan önceki en son yürüyüş
  best: RecordWalk | null; // diğerlerinin en hızlısı
};

export type RecordWalk = { trailId: string; walkedAt: string; durationSeconds: number };

export type RecordStrings = {
  nthTime: (count: number) => string;
  newBest: string;
  faster: (difference: string) => string;
  slower: (difference: string) => string;
  same: string;
  best: (time: string) => string;
};

/** Bundan küçük fark "aynı süre" sayılır: GPS'in başlangıç-bitiş anı zaten bu kadar oynar. */
export const SAME_TIME_SECONDS = 30;

/**
 * Gösterilecek satırlar. İlk kez yürünen rotada boş (söylenecek bir şey yok).
 * formatMinutes: "6 dk", "1 sa 12 dk" gibi; dilden bağımsız kalsın diye dışarıdan veriliyor.
 */
export function recordLines(
  record: TrailRecord,
  durationSeconds: number,
  s: RecordStrings,
  formatMinutes: (minutes: number) => string,
): string[] {
  if (record.attempts < 2) return [];
  const lines = [s.nthTime(record.attempts)];

  if (record.previous) {
    const difference = durationSeconds - record.previous.durationSeconds;
    if (Math.abs(difference) < SAME_TIME_SECONDS) lines.push(s.same);
    else if (difference < 0) lines.push(s.faster(formatMinutes(Math.max(1, Math.round(-difference / 60)))));
    else lines.push(s.slower(formatMinutes(Math.max(1, Math.round(difference / 60)))));
  }

  if (record.isBest) lines.push(s.newBest);
  else if (record.best) lines.push(s.best(formatMinutes(Math.round(record.best.durationSeconds / 60))));
  return lines;
}

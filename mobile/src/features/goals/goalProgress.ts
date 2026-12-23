// Aylık mesafe hedefi: ne kadarı tamam, ayın bu gününe göre önde mi geride mi. Saf hesap, testi goalProgress.test.mjs'de.

/** Hedef seçme ekranındaki hazır değerler (km). */
export const GOAL_PRESETS_KM = [10, 25, 50, 100];
export const MAX_GOAL_KM = 1000;

export type Pace = 'ahead' | 'onTrack' | 'behind';

export type GoalProgress = {
  /** Çubuk için 0–1 (hedef aşılsa da 1). */
  ratio: number;
  /** Yazı için yüzde, 100'ü geçebilir. */
  percent: number;
  reached: boolean;
  remainingMeters: number;
  /** Bugün dahil ayın kalan günleri. */
  daysLeft: number;
  /** Hedefe yetişmek için kalan günlerde günde ortalama. Hedefe ulaşıldıysa 0. */
  perDayMeters: number;
  /** Ayın bugününe kadar "olması gereken"e göre. */
  pace: Pace;
};

/**
 * Ay içindeki ilerleme. Ayın 10'unda, 30 günlük ayda 50 km hedefin üçte biri (≈16,7 km) beklenir;
 * bunun ±%5'i (hedefin) "yolunda" sayılır, üstü önde, altı geride.
 */
export function goalProgress(goalMeters: number, doneMeters: number, now: Date): GoalProgress {
  const daysInMonth = new Date(now.getFullYear(), now.getMonth() + 1, 0).getDate();
  const day = now.getDate();
  const daysLeft = daysInMonth - day + 1;
  const remainingMeters = Math.max(0, goalMeters - doneMeters);
  const expected = (goalMeters * day) / daysInMonth;
  const diff = doneMeters - expected;
  const tolerance = goalMeters * 0.05;

  return {
    ratio: goalMeters > 0 ? Math.min(1, doneMeters / goalMeters) : 0,
    percent: goalMeters > 0 ? Math.floor((doneMeters / goalMeters) * 100) : 0,
    reached: doneMeters >= goalMeters,
    remainingMeters,
    daysLeft,
    perDayMeters: remainingMeters / daysLeft,
    pace: Math.abs(diff) <= tolerance ? 'onTrack' : diff > 0 ? 'ahead' : 'behind',
  };
}

/** "12,5" ya da "12.5" → 12.5 km. Sayı değilse ya da 1–1000 km dışındaysa null. */
export function parseGoalKm(text: string): number | null {
  const value = Number(text.trim().replace(',', '.'));
  if (!Number.isFinite(value) || value < 1 || value > MAX_GOAL_KM) return null;
  return Math.round(value * 10) / 10;
}

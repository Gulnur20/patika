// Uzun parkurların (Likya Yolu, Efeler Yolu…) ilerlemesi. Hiçbir şey import etmiyor: Node ile test ediliyor.

export type LongTrail = {
  key: string;
  name: string;
  stageCount: number;
  walkedStageCount: number;
  distanceMeters: number;
  walkedDistanceMeters: number;
  elevationGainMeters: number;
};

/** Tamamlanma oranı (0–1), etap sayısına göre: "27 etabın 3'ü" ile çubuk aynı şeyi göstersin. */
export function progressRatio(trail: Pick<LongTrail, 'stageCount' | 'walkedStageCount'>) {
  return trail.stageCount > 0 ? trail.walkedStageCount / trail.stageCount : 0;
}

/** Başladıklarım önce (en çok ilerlediğim başta), sonra hiç başlamadıklarım uzundan kısaya, en sonda bitirdiklerim. */
export function sortByProgress<T extends LongTrail>(trails: readonly T[]): T[] {
  const group = (t: T) => (t.walkedStageCount === 0 ? 1 : t.walkedStageCount < t.stageCount ? 0 : 2);
  return [...trails].sort(
    (a, b) => group(a) - group(b) || progressRatio(b) - progressRatio(a) || b.distanceMeters - a.distanceMeters,
  );
}

/** Sıradaki etap: son yürüdüğümden sonraki ilk yürünmemiş; sonda kalmadıysa baştan ilk boş. Hepsi bittiyse null. */
export function nextStage<T extends { walkedAt: string | null }>(stages: readonly T[]): T | null {
  let last = -1;
  stages.forEach((s, i) => {
    if (s.walkedAt) last = i;
  });
  return stages.slice(last + 1).find((s) => !s.walkedAt) ?? stages.find((s) => !s.walkedAt) ?? null;
}

/** Bir etap işaretlenince/işareti kalkınca özet yeniden hesaplanır (sunucudaki kuralla aynı: iki parçalı etap tek sayılır). */
export function withWalked<S extends { trailId: string; number: number; distanceMeters: number; walkedAt: string | null }>(
  details: { trail: LongTrail; stages: S[] },
  trailId: string,
  walkedAt: string | null,
): { trail: LongTrail; stages: S[] } {
  const stages = details.stages.map((s) => (s.trailId === trailId ? { ...s, walkedAt } : s));
  const unfinished = new Set(stages.filter((s) => !s.walkedAt).map((s) => s.number));
  return {
    stages,
    trail: {
      ...details.trail,
      walkedStageCount: new Set(stages.map((s) => s.number)).size - unfinished.size,
      walkedDistanceMeters: stages.reduce((sum, s) => sum + (s.walkedAt ? s.distanceMeters : 0), 0),
    },
  };
}

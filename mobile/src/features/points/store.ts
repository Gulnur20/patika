import { useEffect, useSyncExternalStore } from 'react';

import { offlineTrails } from '@/features/offline/store';
import { api } from '@/lib/api';

import type { MapPoint } from './pointText';

// Rota çevresindeki su ve mola noktaları. Çok seyrek değişir: rota başına uygulama açıkken bir kez istenir;
// telefona indirilmiş rotada telefondaki kopya kullanılır.

const NONE: MapPoint[] = [];
const loaded = new Map<string, MapPoint[]>();
const inFlight = new Set<string>();
const listeners = new Set<() => void>();

async function load(trailId: string) {
  if (loaded.has(trailId) || inFlight.has(trailId)) return;
  inFlight.add(trailId);
  try {
    loaded.set(trailId, (await offlineTrails.get(trailId))?.points ?? (await api.listTrailPoints(trailId)));
    listeners.forEach((l) => l());
  } catch {
    // İnternet yok: noktalar görünmez, rota açılınca yeniden denenir.
  } finally {
    inFlight.delete(trailId);
  }
}

/** Rotanın noktaları; gelene kadar (ve internet yoksa) boş liste. */
export function useTrailPoints(trailId: string | null): MapPoint[] {
  useEffect(() => {
    if (trailId) void load(trailId);
  }, [trailId]);
  return useSyncExternalStore(
    (l) => {
      listeners.add(l);
      return () => listeners.delete(l);
    },
    () => (trailId ? (loaded.get(trailId) ?? NONE) : NONE),
  );
}

import { useEffect, useSyncExternalStore } from 'react';

import { api, type TrailPhoto } from '@/lib/api';

// Rota fotoğraflarının ortak deposu: harita kartı, haritadaki işaretler ve tam ekran görüntüleyici
// aynı listeyi kullanır. Görüntüleyicide silinen fotoğraf kartta da hemen kaybolur.

export type PhotosState =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'done'; photos: TrailPhoto[] };

const cache = new Map<string, PhotosState>();
const listeners = new Set<() => void>();

function set(trailId: string, next: PhotosState) {
  cache.set(trailId, next);
  listeners.forEach((l) => l());
}

/** Sunucuyla aynı sıra: çekildiği an, bilinmiyorsa yüklendiği an. */
function byTakenAt(a: TrailPhoto, b: TrailPhoto) {
  return (a.takenAt ?? a.createdAt).localeCompare(b.takenAt ?? b.createdAt);
}

export const photoStore = {
  /** Rota kartı her açıldığında tazelenir (başka telefondan eklenmiş olabilir). */
  async load(trailId: string) {
    if (cache.get(trailId)?.status !== 'done') set(trailId, { status: 'loading' });
    try {
      set(trailId, { status: 'done', photos: await api.listTrailPhotos(trailId) });
    } catch (e) {
      set(trailId, { status: 'error', message: e instanceof Error ? e.message : String(e) });
    }
  },

  added(trailId: string, photo: TrailPhoto) {
    const current = cache.get(trailId);
    const photos = current?.status === 'done' ? current.photos : [];
    set(trailId, { status: 'done', photos: [...photos, photo].sort(byTakenAt) });
  },

  removed(trailId: string, photoId: string) {
    const current = cache.get(trailId);
    if (current?.status === 'done') {
      set(trailId, { status: 'done', photos: current.photos.filter((p) => p.id !== photoId) });
    }
  },

  get: (trailId: string) => cache.get(trailId) ?? null,

  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => listeners.delete(listener);
  },
};

/** Rotanın fotoğrafları. trailId değişince (ya da ilk açılışta) sunucudan çeker. */
export function useTrailPhotos(trailId: string | null, { refresh = true } = {}): PhotosState | null {
  useEffect(() => {
    if (trailId && (refresh || !photoStore.get(trailId))) void photoStore.load(trailId);
  }, [trailId, refresh]);

  return useSyncExternalStore(photoStore.subscribe, () => (trailId ? photoStore.get(trailId) : null));
}

import { useEffect, useSyncExternalStore } from 'react';

import { api, type TrailSummary } from '@/lib/api';

// Favorilerin ortak deposu: haritadaki kartın yıldızı ve Geçmiş ekranındaki liste aynı bilgiyi kullanır.
// Kartta yıldıza basınca Geçmiş'teki liste de tazelenir.

export type FavoriteList =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'done'; trails: TrailSummary[]; total: number };

/** Listede bir kerede gösterilen favori sayısı (yatay şerit; daha fazlası için sayı yazıyor). */
const LIST_SIZE = 30;

let userId: string | null = null; // hangi hesabın favorileri (çıkış/giriş yapılınca sıfırlanır)
const known = new Map<string, boolean>(); // rota id → favoride mi
let list: FavoriteList | null = null;
let version = 0; // useSyncExternalStore için: her değişiklikte artar
const listeners = new Set<() => void>();

function changed() {
  version++;
  listeners.forEach((l) => l());
}

/** Başka hesaba geçildiyse eski hesabın favorileri görünmesin. */
function switchAccount(id: string | null) {
  if (id !== userId) {
    userId = id;
    known.clear();
    list = null;
  }
}

async function loadList() {
  if (!userId) return;
  const forUser = userId;
  if (!list || list.status !== 'done') {
    list = { status: 'loading' };
    changed();
  }
  try {
    const page = await api.listFavorites(1, LIST_SIZE);
    if (forUser !== userId) return; // bu arada hesap değişti
    page.items.forEach((t) => known.set(t.id, true));
    list = { status: 'done', trails: page.items, total: page.totalCount };
  } catch (e) {
    if (forUser !== userId) return;
    list = { status: 'error', message: e instanceof Error ? e.message : String(e) };
  }
  changed();
}

export const favorites = {
  /** Yıldızı hemen değiştirir, sonra sunucuya yazar; olmazsa geri alıp hatayı fırlatır. */
  async toggle(trailId: string) {
    const next = !known.get(trailId);
    known.set(trailId, next);
    changed();
    try {
      await (next ? api.addFavorite(trailId) : api.removeFavorite(trailId));
    } catch (e) {
      known.set(trailId, !next);
      changed();
      throw e;
    }
    void loadList();
  },

  reloadList: loadList,

  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => listeners.delete(listener);
  },
};

/** Rota favoride mi? Bilinmiyorsa sunucuya sorar; o sırada (ve giriş yapılmamışsa) null. */
export function useIsFavorite(trailId: string, accountId: string | null): boolean | null {
  switchAccount(accountId);
  useEffect(() => {
    if (!accountId || known.has(trailId)) return;
    api
      .getTrail(trailId)
      .then((t) => {
        if (accountId !== userId) return;
        known.set(trailId, t.isFavorite);
        changed();
      })
      .catch(() => {}); // bilinmiyor kalır; yıldız soluk görünür
  }, [trailId, accountId]);

  useSyncExternalStore(favorites.subscribe, () => version);
  return accountId ? (known.get(trailId) ?? null) : null;
}

/** Geçmiş ekranındaki favori şeridi. İlk kullanımda yükler. */
export function useFavoriteList(accountId: string | null): FavoriteList | null {
  switchAccount(accountId);
  useEffect(() => {
    if (accountId && !list) void loadList();
  }, [accountId]);

  useSyncExternalStore(favorites.subscribe, () => version);
  return accountId ? list : null;
}

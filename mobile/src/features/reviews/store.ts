import { useEffect, useSyncExternalStore } from 'react';

import { auth } from '@/features/auth/store';
import { api, type TrailReview, type TrailReviews } from '@/lib/api';

// Rota yorumlarının ortak deposu: haritadaki kartın yıldız özeti ve yorumlar ekranı aynı bilgiyi
// kullanır. Yorum yazılınca kart da hemen yeni ortalamayı gösterir.

const PAGE_SIZE = 20;

export type ReviewsState =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | {
      status: 'done';
      averageRating: number | null;
      reviewCount: number;
      myReview: TrailReview | null;
      items: TrailReview[];
      page: number;
      hasMore: boolean;
      loadingMore: boolean;
    };

const states = new Map<string, ReviewsState>();
const listeners = new Set<() => void>();

function set(trailId: string, state: ReviewsState) {
  states.set(trailId, state);
  listeners.forEach((l) => l());
}

function fromPage(r: TrailReviews, previous: TrailReview[] = []): ReviewsState {
  const items = [...previous, ...r.items.filter((i) => !previous.some((p) => p.id === i.id))];
  return {
    status: 'done',
    averageRating: r.averageRating,
    reviewCount: r.reviewCount,
    myReview: r.myReview,
    items,
    page: r.page,
    hasMore: items.length < r.reviewCount,
    loadingMore: false,
  };
}

async function load(trailId: string) {
  if (states.get(trailId)?.status !== 'done') set(trailId, { status: 'loading' });
  try {
    set(trailId, fromPage(await api.listReviews(trailId, 1, PAGE_SIZE)));
  } catch (e) {
    set(trailId, { status: 'error', message: e instanceof Error ? e.message : String(e) });
  }
}

export const reviews = {
  reload: load,

  async loadMore(trailId: string) {
    const state = states.get(trailId);
    if (state?.status !== 'done' || !state.hasMore || state.loadingMore) return;
    set(trailId, { ...state, loadingMore: true });
    try {
      set(trailId, fromPage(await api.listReviews(trailId, state.page + 1, PAGE_SIZE), state.items));
    } catch {
      set(trailId, { ...state, loadingMore: false }); // listenin sonuna gelince tekrar denenir
    }
  },

  /** Yorumu kaydeder ve listeyi tazeler (ortalama, sıra değişti). Hata olursa fırlatır. */
  async save(trailId: string, rating: number, text: string) {
    await api.saveReview(trailId, { rating, text: text.trim() || null });
    await load(trailId);
  },

  async remove(trailId: string) {
    await api.deleteReview(trailId);
    await load(trailId);
  },

};

// Hesap değişince (giriş, çıkış) "benim yorumum" bilgisi eski hesaba ait kalmasın: hepsini unut.
let accountId: string | null = null;
auth.subscribe(() => {
  const state = auth.getState();
  const id = state.status === 'signedIn' ? state.user.id : null;
  if (id === accountId) return;
  accountId = id;
  states.clear();
  listeners.forEach((l) => l());
});

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

/** Rotanın yorumları; ilk kullanımda yüklenir. trailId null ise null. */
export function useReviews(trailId: string | null): ReviewsState | null {
  const state = useSyncExternalStore(subscribe, () => (trailId ? (states.get(trailId) ?? null) : null));
  // state de bağımlılık: hesap değişince depo boşalır (state null olur) ve yeniden yüklenir.
  useEffect(() => {
    if (trailId && !states.has(trailId)) void load(trailId);
  }, [trailId, state]);
  return trailId ? (state ?? { status: 'loading' }) : null;
}

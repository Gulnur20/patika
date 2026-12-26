import { useCallback, useEffect, useRef, useState } from 'react';

import { pace } from '@/features/pace/store';
import { api, type TrailStats, type TrailSummary } from '@/lib/api';

const PAGE_SIZE = 20;

export type MyHistory = {
  status: 'loading' | 'ready' | 'error';
  error: string | null;
  stats: TrailStats | null;
  trails: TrailSummary[];
  total: number;
  /** Haritada planladığım rotalar (yürüyüş listesinden ayrı). */
  planned: TrailSummary[];
  refreshing: boolean; // aşağı çekip yenileme
  loadingMore: boolean; // liste sonuna gelince sonraki sayfa
  hasMore: boolean;
};

const INITIAL: MyHistory = {
  status: 'loading',
  error: null,
  stats: null,
  trails: [],
  total: 0,
  planned: [],
  refreshing: false,
  loadingMore: false,
  hasMore: false,
};

/**
 * Geçmiş ekranının verisi: istatistikler + sayfa sayfa rotalarım.
 * userId değişince (çıkış/başka hesapla giriş) her şey sıfırlanır.
 */
export function useMyHistory(userId: string | null) {
  const [state, setState] = useState<MyHistory>(INITIAL);
  const page = useRef(1);
  // Her yenilemede artar. Geç gelen eski cevaplar (ör. hesap değişti) bu sayıyla ayıklanır.
  const generation = useRef(0);

  const reload = useCallback(
    async (mode: 'initial' | 'refresh' = 'refresh') => {
      if (!userId) return;
      const gen = ++generation.current;
      setState((s) => (mode === 'initial' ? INITIAL : { ...s, refreshing: true }));
      try {
        // İkisi aynı anda: biri beklerken diğeri de yolda.
        const [stats, first, planned] = await Promise.all([
          api.getMyStats(),
          api.listMyTrails(1, PAGE_SIZE, false),
          api.listMyTrails(1, 50, true),
        ]);
        if (gen !== generation.current) return;
        page.current = 1;
        setState({
          status: 'ready',
          error: null,
          stats,
          trails: first.items,
          total: first.totalCount,
          planned: planned.items,
          refreshing: false,
          loadingMore: false,
          hasMore: first.page < first.totalPages,
        });
      } catch (e) {
        if (gen !== generation.current) return;
        // Önceden yüklenmiş liste varsa onu silmiyoruz, sadece hatayı gösteriyoruz.
        setState((s) => ({
          ...s,
          status: s.status === 'ready' ? 'ready' : 'error',
          error: e instanceof Error ? e.message : String(e),
          refreshing: false,
        }));
      }
    },
    [userId],
  );

  const loadMore = useCallback(async () => {
    if (!userId || state.loadingMore || !state.hasMore || state.refreshing) return;
    const gen = generation.current;
    setState((s) => ({ ...s, loadingMore: true }));
    try {
      const next = await api.listMyTrails(page.current + 1, PAGE_SIZE, false);
      if (gen !== generation.current) return;
      page.current = next.page;
      setState((s) => {
        // Bu arada yeni rota eklendiyse sayfalar kayar; aynı rotayı iki kez göstermeyelim.
        const seen = new Set(s.trails.map((t) => t.id));
        return {
          ...s,
          trails: [...s.trails, ...next.items.filter((t) => !seen.has(t.id))],
          total: next.totalCount,
          loadingMore: false,
          hasMore: next.page < next.totalPages,
        };
      });
    } catch {
      if (gen === generation.current) setState((s) => ({ ...s, loadingMore: false }));
    }
  }, [userId, state.loadingMore, state.hasMore, state.refreshing]);

  /** Silindikten sonra: listeden hemen çıkar, istatistikleri sunucudan tazele. */
  const remove = useCallback(
    async (id: string) => {
      await api.deleteTrail(id);
      void pace.refresh();
      setState((s) => ({
        ...s,
        trails: s.trails.filter((t) => t.id !== id),
        total: s.trails.some((t) => t.id === id) ? Math.max(0, s.total - 1) : s.total,
        planned: s.planned.filter((t) => t.id !== id),
      }));
      void reload();
    },
    [reload],
  );

  useEffect(() => {
    if (userId) void reload('initial');
    else {
      generation.current++;
      setState(INITIAL);
    }
  }, [userId, reload]);

  return { ...state, reload, loadMore, remove };
}

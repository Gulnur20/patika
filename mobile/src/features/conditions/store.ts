import { useEffect, useSyncExternalStore } from 'react';

import { auth } from '@/features/auth/store';
import { api, type TrailCondition, type TrailConditionType } from '@/lib/api';

// Yol uyarılarının ortak deposu: haritadaki kart, harita işaretleri, takip ekranı ve bildirim ekranı
// aynı listeyi kullanır. Bildirim yapılınca hepsi hemen güncellenir.

export type ConditionsState =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  /** loadedAt: listenin geldiği an; "2 gün önce" bu ana göre yazılır (ekran çizilirken saat okunmasın). */
  | { status: 'done'; items: TrailCondition[]; loadedAt: number };

const states = new Map<string, ConditionsState>();
const listeners = new Set<() => void>();

function set(trailId: string, state: ConditionsState) {
  states.set(trailId, state);
  listeners.forEach((l) => l());
}

// Kart, harita işaretleri ve takip ekranı aynı anda isteyebilir: aynı rota için tek istek gitsin.
const inFlight = new Map<string, Promise<void>>();

function load(trailId: string): Promise<void> {
  const running = inFlight.get(trailId);
  if (running) return running;
  const promise = fetchList(trailId).finally(() => inFlight.delete(trailId));
  inFlight.set(trailId, promise);
  return promise;
}

async function fetchList(trailId: string) {
  if (states.get(trailId)?.status !== 'done') set(trailId, { status: 'loading' });
  try {
    const items = await api.listConditions(trailId);
    set(trailId, { status: 'done', items, loadedAt: Date.now() });
  } catch (e) {
    // Elde liste varsa (ör. internet gitti) onu göstermeye devam et.
    if (states.get(trailId)?.status !== 'done')
      set(trailId, { status: 'error', message: e instanceof Error ? e.message : String(e) });
  }
}

export const conditions = {
  reload: load,

  /** Bildirir ve listeyi tazeler. Hata olursa fırlatır (ApiError.fields: note, location). */
  async report(
    trailId: string,
    type: TrailConditionType,
    note: string,
    location: { latitude: number; longitude: number } | null,
  ) {
    const saved = await api.reportCondition(trailId, {
      type,
      note: note.trim() || null,
      latitude: location?.latitude ?? null,
      longitude: location?.longitude ?? null,
    });
    await load(trailId);
    return saved;
  },

  async remove(trailId: string, id: string) {
    await api.deleteCondition(id);
    const state = states.get(trailId);
    if (state?.status === 'done') set(trailId, { ...state, items: state.items.filter((c) => c.id !== id) });
  },
};

// Hesap değişince "silebilir miyim" bilgisi eski hesaba ait kalmasın: hepsini unut.
let accountId: string | null = null;
auth.subscribe(() => {
  const state = auth.getState();
  const id = state.status === 'signedIn' ? state.user.id : null;
  if (id === accountId) return;
  accountId = id;
  states.clear();
  listeners.forEach((l) => l());
});

/** Rotanın uyarıları; ilk kullanımda sunucudan yüklenir. trailId null ise null. */
export function useConditions(trailId: string | null): ConditionsState | null {
  const state = useSyncExternalStore(
    (l) => {
      listeners.add(l);
      return () => listeners.delete(l);
    },
    () => (trailId ? (states.get(trailId) ?? null) : null),
  );

  // Rota açılınca tazele (uyarılar gün içinde değişebilir); hesap değişip depo boşalınca da.
  const missing = trailId != null && state == null;
  useEffect(() => {
    if (trailId) void load(trailId);
  }, [trailId, missing]);

  return trailId ? (state ?? { status: 'loading' }) : null;
}

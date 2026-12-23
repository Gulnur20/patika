import AsyncStorage from '@react-native-async-storage/async-storage';
import { useEffect, useSyncExternalStore } from 'react';

// Aylık mesafe hedefi telefonda, hesaba göre ayrı saklanır (aynı telefonda iki hesap karışmasın).
// Sunucuya gitmez: kişisel bir hatırlatma, başkası görmez.

const key = (accountId: string) => `patika.goal.v1.${accountId}`;

/** undefined: henüz okunmadı, null: hedef yok, sayı: metre. */
const goalsByAccount: Record<string, number | null | undefined> = {};
const loading = new Set<string>();
const listeners = new Set<() => void>();
const notify = () => listeners.forEach((l) => l());

async function load(accountId: string) {
  if (goalsByAccount[accountId] !== undefined || loading.has(accountId)) return;
  loading.add(accountId);
  try {
    const saved = await AsyncStorage.getItem(key(accountId));
    const meters = saved ? Number(saved) : NaN;
    goalsByAccount[accountId] = Number.isFinite(meters) && meters > 0 ? meters : null;
  } catch {
    goalsByAccount[accountId] = null;
  } finally {
    loading.delete(accountId);
    notify();
  }
}

export const goals = {
  /** Hedefi kaydet; null hedefi kaldırır. */
  async set(accountId: string, meters: number | null) {
    goalsByAccount[accountId] = meters;
    notify();
    if (meters == null) await AsyncStorage.removeItem(key(accountId));
    else await AsyncStorage.setItem(key(accountId), String(meters));
  },
};

/** Hesabın aylık hedefi (metre). undefined: okunuyor, null: hedef yok. */
export function useGoal(accountId: string | null): number | null | undefined {
  const value = useSyncExternalStore(
    (l) => {
      listeners.add(l);
      return () => {
        listeners.delete(l);
      };
    },
    () => (accountId ? goalsByAccount[accountId] : null),
  );
  useEffect(() => {
    if (accountId) void load(accountId);
  }, [accountId]);
  return value;
}

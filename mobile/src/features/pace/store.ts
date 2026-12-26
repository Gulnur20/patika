import AsyncStorage from '@react-native-async-storage/async-storage';
import { useSyncExternalStore } from 'react';

import { auth } from '@/features/auth/store';
import { api } from '@/lib/api';

// Kişisel hız katsayısı: rota kartı ve takip ekranı "sana göre" süreyi bununla hesaplar. Telefonda da
// saklanır ki dağda internet yokken de görünsün.

const keyOf = (accountId: string) => `patika.pace.v1.${accountId}`;

let accountId: string | null = null;
let factor: number | null = null;
const listeners = new Set<() => void>();

function set(next: number | null) {
  if (next === factor) return;
  factor = next;
  listeners.forEach((l) => l());
}

/** Sunucudan tazeler: açılışta, yeni yürüyüş kaydedilince ya da silinince. */
async function refresh() {
  const id = accountId;
  if (!id) return;
  try {
    const next = (await api.getMyPace()).factor;
    if (id !== accountId) return; // bu arada hesap değişti
    set(next);
    await AsyncStorage.setItem(keyOf(id), JSON.stringify(next));
  } catch {
    // İnternet yok: telefondaki son değer kalır.
  }
}

function followAccount() {
  const state = auth.getState();
  const id = state.status === 'signedIn' ? state.user.id : null;
  if (id === accountId) return;
  accountId = id;
  set(null);
  if (!id) return;
  void AsyncStorage.getItem(keyOf(id))
    .then((raw) => {
      if (raw && id === accountId) set(JSON.parse(raw) as number | null);
    })
    .catch(() => {})
    .then(refresh);
}

auth.subscribe(followAccount);
followAccount();

export const pace = { refresh };

/** Katsayı; giriş yoksa ya da 3'ten az yürüyüş varsa null. */
export function usePaceFactor() {
  return useSyncExternalStore(
    (l) => {
      listeners.add(l);
      return () => listeners.delete(l);
    },
    () => factor,
  );
}

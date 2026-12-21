import { useEffect, useSyncExternalStore } from 'react';

import { api, type TrailList } from '@/lib/api';

// "Listelerim": Geçmiş ekranındaki şerit, liste ekranı ve "Listeye ekle" aynı bilgiyi kullanır.
// Bir yerde liste değişince (ad, rota ekleme/çıkarma, silme) reload() çağrılır, şerit de tazelenir.

export type MyLists =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'done'; lists: TrailList[] };

let userId: string | null = null; // hangi hesabın listeleri (çıkış/giriş yapılınca sıfırlanır)
let state: MyLists | null = null;
let version = 0;
const listeners = new Set<() => void>();

function changed() {
  version++;
  listeners.forEach((l) => l());
}

function switchAccount(id: string | null) {
  if (id !== userId) {
    userId = id;
    state = null;
  }
}

async function reload() {
  if (!userId) return;
  const forUser = userId;
  if (state?.status !== 'done') {
    state = { status: 'loading' };
    changed();
  }
  try {
    const lists = await api.listMyLists();
    if (forUser !== userId) return; // bu arada hesap değişti
    state = { status: 'done', lists };
  } catch (e) {
    if (forUser !== userId) return;
    // Zaten liste varsa eskisini göstermeye devam et; ilk yüklemede hatayı göster.
    if (state?.status === 'done') return;
    state = { status: 'error', message: e instanceof Error ? e.message : String(e) };
  }
  changed();
}

export const myLists = {
  reload,
  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => listeners.delete(listener);
  },
};

/** Geçmiş ekranındaki "Listelerim" şeridi. İlk kullanımda yükler. */
export function useMyLists(accountId: string | null): MyLists | null {
  switchAccount(accountId);
  useEffect(() => {
    if (accountId && !state) void reload();
  }, [accountId]);

  useSyncExternalStore(myLists.subscribe, () => version);
  return accountId ? state : null;
}

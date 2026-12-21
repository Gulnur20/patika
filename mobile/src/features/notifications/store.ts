import { AppState } from 'react-native';
import { useSyncExternalStore } from 'react';

import { auth } from '@/features/auth/store';
import { api, type AppNotification } from '@/lib/api';

// Bildirim kutusunun ortak deposu: sekmedeki rozet (okunmamış sayısı) ve bildirimler ekranı.
// Sayı uygulama öne gelince, giriş yapınca ve telefona bildirim düşünce tazelenir.

const PAGE_SIZE = 20;

export type InboxState = {
  unread: number;
  list:
    | { status: 'idle' }
    | { status: 'loading' }
    | { status: 'error'; message: string }
    | { status: 'done'; items: AppNotification[]; page: number; hasMore: boolean; loadingMore: boolean };
};

const empty: InboxState = { unread: 0, list: { status: 'idle' } };
let state: InboxState = empty;
const listeners = new Set<() => void>();

function set(next: InboxState) {
  state = next;
  listeners.forEach((l) => l());
}

const signedIn = () => auth.getState().status === 'signedIn';

async function refreshCount() {
  if (!signedIn()) return;
  try {
    const { count } = await api.unreadNotificationCount();
    if (signedIn()) set({ ...state, unread: count });
  } catch {
    // internet yoksa rozet eski sayıyla kalır
  }
}

async function load() {
  if (!signedIn()) return;
  if (state.list.status !== 'done') set({ ...state, list: { status: 'loading' } });
  try {
    const page = await api.listNotifications(1, PAGE_SIZE);
    set({
      unread: page.unreadCount,
      list: { status: 'done', items: page.items, page: 1, hasMore: page.items.length === PAGE_SIZE, loadingMore: false },
    });
  } catch (e) {
    if (state.list.status !== 'done')
      set({ ...state, list: { status: 'error', message: e instanceof Error ? e.message : String(e) } });
  }
}

export const inbox = {
  refreshCount,
  load,

  async loadMore() {
    const list = state.list;
    if (list.status !== 'done' || !list.hasMore || list.loadingMore) return;
    set({ ...state, list: { ...list, loadingMore: true } });
    try {
      const page = await api.listNotifications(list.page + 1, PAGE_SIZE);
      const items = [...list.items, ...page.items.filter((n) => !list.items.some((o) => o.id === n.id))];
      set({
        unread: page.unreadCount,
        list: { status: 'done', items, page: list.page + 1, hasMore: page.items.length === PAGE_SIZE, loadingMore: false },
      });
    } catch {
      set({ ...state, list: { ...list, loadingMore: false } });
    }
  },

  /** ids null: hepsi. Ekranda hemen okunmuş görünür, sunucuya arkadan gider. */
  async markRead(ids: string[] | null) {
    const list = state.list;
    if (list.status === 'done') {
      const marked = list.items.filter((n) => !n.isRead && (ids === null || ids.includes(n.id))).length;
      set({
        unread: Math.max(0, state.unread - marked),
        list: { ...list, items: list.items.map((n) => (ids === null || ids.includes(n.id) ? { ...n, isRead: true } : n)) },
      });
    }
    try {
      await api.markNotificationsRead(ids);
    } catch {
      void refreshCount(); // olmadıysa gerçek sayıya dön
    }
  },
};

// Giriş/çıkış: başka hesabın bildirimleri görünmesin.
let accountId: string | null = null;
auth.subscribe(() => {
  const s = auth.getState();
  const id = s.status === 'signedIn' ? s.user.id : null;
  if (id === accountId) return;
  accountId = id;
  set(empty);
  if (id) void refreshCount();
});

// Uygulama arka plandan öne gelince rozet güncellensin.
AppState.addEventListener('change', (next) => {
  if (next === 'active') void refreshCount();
});

export function useInbox() {
  return useSyncExternalStore(
    (l) => {
      listeners.add(l);
      return () => listeners.delete(l);
    },
    () => state,
  );
}

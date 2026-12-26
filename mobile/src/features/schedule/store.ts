import AsyncStorage from '@react-native-async-storage/async-storage';
import { useEffect, useSyncExternalStore } from 'react';

import { cancelReminder, scheduleReminder } from '@/features/notifications/local';
import { t } from '@/lib/i18n';

import { clockText, reminderTime, sameDay, upcoming, type PlannedWalk } from './schedule';

// "Cumartesi 09:00'da bu rotayı yürüyeceğim": planlar telefonda, hesaba göre ayrı saklanır; sunucuya gitmez.
// Hatırlatmayı telefonun kendisi verir, internet gerekmez. Bir rotanın tek planı olur; yenisi eskisinin yerine geçer.

const PREFIX = 'patika.schedule.v1.';
const keyOf = (accountId: string | null) => `${PREFIX}${accountId ?? 'guest'}`;

const EMPTY: PlannedWalk[] = [];
const plansByKey = new Map<string, PlannedWalk[]>();
const loading = new Map<string, Promise<PlannedWalk[]>>();
const listeners = new Set<() => void>();

function set(key: string, plans: PlannedWalk[]) {
  plansByKey.set(key, plans);
  listeners.forEach((l) => l());
}

function load(key: string): Promise<PlannedWalk[]> {
  const known = plansByKey.get(key);
  if (known) return Promise.resolve(known);
  let pending = loading.get(key);
  if (!pending) {
    pending = AsyncStorage.getItem(key)
      .then((raw) => upcoming(raw ? (JSON.parse(raw) as PlannedWalk[]) : [], new Date()))
      .catch(() => [])
      .then((plans) => {
        set(key, plans);
        return plans;
      });
    loading.set(key, pending);
  }
  return pending;
}

async function save(key: string, plans: PlannedWalk[]) {
  const sorted = upcoming(plans, new Date());
  set(key, sorted);
  if (sorted.length > 0) await AsyncStorage.setItem(key, JSON.stringify(sorted));
  else await AsyncStorage.removeItem(key);
}

export type SaveResult = { remindAt: Date | null; permissionDenied: boolean };

export const schedule = {
  /** Planı kaydeder ve hatırlatmayı kurar. Bildirim izni yoksa plan yine kaydedilir. */
  async save(accountId: string | null, trail: { id: string; title: string; estimatedMinutes: number }, startsAt: Date): Promise<SaveResult> {
    const key = keyOf(accountId);
    const plans = await load(key);
    await cancelReminder(plans.find((p) => p.trailId === trail.id)?.reminderId ?? null);

    const remindAt = reminderTime(startsAt, new Date());
    const reminderId = remindAt
      ? await scheduleReminder({
          title: sameDay(remindAt, startsAt)
            ? t.schedule.remindToday(clockText(startsAt))
            : t.schedule.remindTomorrow(clockText(startsAt)),
          body: t.schedule.remindBody(trail.title),
          at: remindAt,
          trailId: trail.id,
        }).catch(() => null)
      : null;

    const plan: PlannedWalk = {
      trailId: trail.id,
      title: trail.title,
      estimatedMinutes: trail.estimatedMinutes,
      startsAt: startsAt.toISOString(),
      reminderId,
    };
    await save(key, [...(plansByKey.get(key) ?? []).filter((p) => p.trailId !== trail.id), plan]);
    return { remindAt: reminderId ? remindAt : null, permissionDenied: remindAt !== null && reminderId === null };
  },

  async remove(accountId: string | null, trailId: string) {
    const key = keyOf(accountId);
    const plans = await load(key);
    const plan = plans.find((p) => p.trailId === trailId);
    if (!plan) return;
    await cancelReminder(plan.reminderId);
    await save(key, (plansByKey.get(key) ?? []).filter((p) => p.trailId !== trailId));
  },

  /** Hesap silinince planları ve kurulmuş hatırlatmaları da gider. */
  async clear(accountId: string) {
    const key = keyOf(accountId);
    for (const plan of await load(key)) await cancelReminder(plan.reminderId);
    set(key, []);
    await AsyncStorage.removeItem(key);
  },

  /** Telefonda (herhangi bir hesapta) kayıtlı plan var mı? */
  hasAny: async () => (await AsyncStorage.getAllKeys()).some((k) => k.startsWith(PREFIX)),
};

/** Hesabın yaklaşan yürüyüşleri, en yakın olan önce. */
export function usePlannedWalks(accountId: string | null): PlannedWalk[] {
  const key = keyOf(accountId);
  useEffect(() => {
    void load(key);
  }, [key]);
  return useSyncExternalStore(
    (l) => {
      listeners.add(l);
      return () => {
        listeners.delete(l);
      };
    },
    () => plansByKey.get(key) ?? EMPTY,
  );
}

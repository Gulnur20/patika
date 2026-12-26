import { router } from 'expo-router';
import { Platform } from 'react-native';

import { inbox } from '@/features/notifications/store';
import { t } from '@/lib/i18n';
import { showTrailOnMap } from '@/lib/navigation';

// Telefonun kendi kurduğu hatırlatmalar (yürüyüş planı) ve bildirime dokununca rotayı açma. Sunucudan gelen
// bildirimler (push) push.ts'de. Hatırlatmalar internet istemez ve Expo Go'da da çalışır.

const REMINDER_CHANNEL = 'reminders';

export type NotificationsModule = typeof import('expo-notifications');

let module: Promise<NotificationsModule | null> | null = null;
/** Modül gerektiğinde yüklenir: Expo Go'da yüklemek terminale uyarı basıyor, plan yokken basmasın. */
export function loadNotifications(): Promise<NotificationsModule | null> {
  module ??= Platform.OS === 'web' ? Promise.resolve(null) : import('expo-notifications').catch(() => null);
  return module;
}

let listening = false;

/** Uygulama açıkken gelen bildirim de üstte görünsün; bildirime dokununca rota haritada açılsın. */
export async function listenToNotifications() {
  if (listening) return;
  listening = true;
  const N = await loadNotifications();
  if (!N) return;
  N.setNotificationHandler({
    handleNotification: async () => {
      void inbox.refreshCount();
      return { shouldShowBanner: true, shouldShowList: true, shouldPlaySound: false, shouldSetBadge: false };
    },
  });

  const open = (data: unknown) => {
    const trailId = (data as { trailId?: unknown } | null)?.trailId;
    if (typeof trailId === 'string') {
      if (router.canDismiss()) router.dismissAll(); // açık bir pencere varsa kapat, haritaya dön
      showTrailOnMap(trailId);
    }
    void inbox.refreshCount();
  };
  N.addNotificationResponseReceivedListener((response) => open(response.notification.request.content.data));

  // Uygulama kapalıyken bildirime dokunularak açıldıysa.
  const last = await N.getLastNotificationResponseAsync();
  if (last) {
    await N.clearLastNotificationResponseAsync();
    open(last.notification.request.content.data);
  }
}

/** Hatırlatmayı telefona kurar (gerekirse izin ister). İzin verilmezse null. */
export async function scheduleReminder(r: { title: string; body: string; at: Date; trailId: string }): Promise<string | null> {
  const N = await loadNotifications();
  if (!N) return null;
  // Android 13+: kanal olmadan izin penceresi çıkmıyor.
  await N.setNotificationChannelAsync(REMINDER_CHANNEL, {
    name: t.schedule.channelName,
    importance: N.AndroidImportance.HIGH,
  });
  const current = await N.getPermissionsAsync();
  const { status } = current.status === 'granted' ? current : await N.requestPermissionsAsync();
  if (status !== 'granted') return null;

  void listenToNotifications();
  return N.scheduleNotificationAsync({
    content: { title: r.title, body: r.body, data: { trailId: r.trailId } },
    trigger: { type: N.SchedulableTriggerInputTypes.DATE, date: r.at, channelId: REMINDER_CHANNEL },
  });
}

export async function cancelReminder(id: string | null) {
  if (id) await (await loadNotifications())?.cancelScheduledNotificationAsync(id).catch(() => {});
}

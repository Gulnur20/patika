import AsyncStorage from '@react-native-async-storage/async-storage';
import Constants, { ExecutionEnvironment } from 'expo-constants';
import { router } from 'expo-router';
import { Platform } from 'react-native';

import { auth } from '@/features/auth/store';
import { inbox } from '@/features/notifications/store';
import { api } from '@/lib/api';
import { t } from '@/lib/i18n';
import { showTrailOnMap } from '@/lib/navigation';

// Telefona anlık bildirim (push), Android ve iPhone. Çalışması için: uygulamanın kendi kurulumu (Expo Go'da
// push yok), EAS proje kimliği; Android'de ayrıca Firebase, iPhone'da Apple'ın push
// anahtarı (EAS kendisi kurar). Bkz. app.config.ts, docs/yayin.md. Biri eksikse bildirimler sadece uygulama
// içindeki kutuda görünür; uygulama hiçbir yerde hata vermez.

const TOKEN_KEY = 'patika.pushToken.v1';
const CHANNEL_ID = 'default'; // sunucu da bu kanala gönderiyor (ExpoPushSender)

type NotificationsModule = typeof import('expo-notifications');

const isExpoGo = Constants.executionEnvironment === ExecutionEnvironment.StoreClient;

function projectId(): string | undefined {
  return Constants.expoConfig?.extra?.eas?.projectId ?? Constants.easConfig?.projectId;
}

export type PushStatus = 'unavailable' | 'off' | 'on' | 'denied';

/** Expo Go'da modülü hiç yükleme: push orada yok, yüklemek uyarı basıyor. */
let module: Promise<NotificationsModule | null> | null = null;
function notifications(): Promise<NotificationsModule | null> {
  module ??= Platform.OS === 'web' || isExpoGo || !projectId()
    ? Promise.resolve(null)
    : import('expo-notifications').catch(() => null);
  return module;
}

export async function pushStatus(): Promise<PushStatus> {
  const N = await notifications();
  if (!N) return 'unavailable';
  const { status } = await N.getPermissionsAsync();
  if (status === 'denied') return 'denied';
  return status === 'granted' && (await AsyncStorage.getItem(TOKEN_KEY)) ? 'on' : 'off';
}

/** İzin ister, Expo push adresini alır ve sunucuya kaydeder. */
export async function enablePush(): Promise<PushStatus> {
  const N = await notifications();
  if (!N) return 'unavailable';

  // Android 13+: kanal olmadan izin penceresi çıkmıyor; push adresinden önce kanal kurulmalı.
  await N.setNotificationChannelAsync(CHANNEL_ID, {
    name: t.notifications.channelName,
    importance: N.AndroidImportance.HIGH,
  });
  const current = await N.getPermissionsAsync();
  const { status } = current.status === 'granted' ? current : await N.requestPermissionsAsync();
  if (status !== 'granted') return 'denied';

  const { data: token } = await N.getExpoPushTokenAsync({ projectId: projectId() });
  await api.savePushToken(token);
  await AsyncStorage.setItem(TOKEN_KEY, token);
  return 'on';
}

/** Çıkışta: bu telefona artık o hesabın bildirimleri gelmesin. */
async function disablePush() {
  const token = await AsyncStorage.getItem(TOKEN_KEY);
  if (!token) return;
  await AsyncStorage.removeItem(TOKEN_KEY);
  await api.removePushToken(token).catch(() => {}); // internet yoksa: sunucu ilk gönderimde zaten anlar
}

/**
 * Uygulama açılınca bir kez: uygulama açıkken gelen bildirim de üstte görünsün ve rozeti tazelesin;
 * bildirime dokununca rota haritada açılsın (uygulama kapalıyken dokunulduysa da).
 */
export async function setupPush() {
  const N = await notifications();

  // Giriş yapınca (izin önceden verilmişse) adresi bu hesaba bağla; çıkınca kopar.
  let accountId: string | null = null;
  auth.subscribe(() => {
    const s = auth.getState();
    const id = s.status === 'signedIn' ? s.user.id : s.status === 'signedOut' ? null : accountId;
    if (id === accountId) return;
    const previous = accountId;
    accountId = id;
    if (previous && !id) void disablePush();
    if (id) void pushStatus().then((status) => (status === 'on' ? enablePush() : null)).catch(() => {});
  });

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

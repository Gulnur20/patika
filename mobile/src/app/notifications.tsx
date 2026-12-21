import { router } from 'expo-router';
import { useEffect, useState } from 'react';
import { ActivityIndicator, FlatList, Pressable, StyleSheet, Text, View } from 'react-native';

import { timeAgo } from '@/features/conditions/conditionText';
import { notificationEmoji, notificationText } from '@/features/notifications/notificationText';
import { enablePush, pushStatus, type PushStatus } from '@/features/notifications/push';
import { inbox, useInbox } from '@/features/notifications/store';
import type { AppNotification } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { showTrailOnMap } from '@/lib/navigation';
import { colors, themed, useThemeScheme } from '@/lib/theme';

/** Bildirim kutusu: rotalarıma gelen yorum, fotoğraf ve yol uyarıları; favori rotalarımdaki ciddi uyarılar. */
export default function NotificationsScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const { unread, list } = useInbox();
  // "2 gün önce" ekran açıldığı ana göre: çizim sırasında saat okunmasın.
  const [now] = useState(() => Date.now());

  useEffect(() => {
    void inbox.load();
  }, []);

  function open(n: AppNotification) {
    if (!n.isRead) void inbox.markRead([n.id]);
    router.dismissAll();
    showTrailOnMap(n.trailId);
  }

  return (
    <FlatList
      style={styles.container}
      contentContainerStyle={styles.content}
      data={list.status === 'done' ? list.items : []}
      keyExtractor={(n) => n.id}
      onEndReached={() => void inbox.loadMore()}
      onEndReachedThreshold={0.5}
      ListHeaderComponent={
        <View style={styles.header}>
          <PushCard />
          {unread > 0 && (
            <Pressable onPress={() => void inbox.markRead(null)} hitSlop={8} style={styles.markAll}>
              <Text style={styles.link}>{t.notifications.markAllRead}</Text>
            </Pressable>
          )}
        </View>
      }
      ListEmptyComponent={
        list.status === 'error' ? (
          <Text style={styles.error}>{list.message}</Text>
        ) : list.status === 'done' ? (
          <Text style={styles.muted}>{t.notifications.empty}</Text>
        ) : (
          <ActivityIndicator color={colors.primary} />
        )
      }
      ListFooterComponent={
        list.status === 'done' && list.loadingMore ? <ActivityIndicator color={colors.primary} /> : undefined
      }
      renderItem={({ item }) => (
        <Pressable
          onPress={() => open(item)}
          style={({ pressed }) => [styles.item, !item.isRead && styles.itemUnread, pressed && { opacity: 0.7 }]}
          accessibilityRole="button"
        >
          <Text style={styles.emoji}>{notificationEmoji(item)}</Text>
          <View style={styles.flex}>
            <Text style={[styles.text, !item.isRead && styles.bold]}>
              {notificationText(item, t.notifications, (type) => t.conditions.types[type])}
            </Text>
            <Text style={styles.muted}>{timeAgo(item.createdAt, now, t.conditions)}</Text>
          </View>
          {!item.isRead && <View style={styles.dot} />}
        </Pressable>
      )}
    />
  );
}

/** Telefona da bildirim gelsin mi? APK'da açılabilir; Expo Go'da sadece bilgi verir. */
function PushCard() {
  const [status, setStatus] = useState<PushStatus | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    pushStatus()
      .then(setStatus)
      .catch(() => setStatus('unavailable'));
  }, []);

  async function onEnable() {
    setBusy(true);
    setError(null);
    try {
      setStatus(await enablePush());
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  if (status === null) return null;
  if (status === 'on') return <Text style={styles.pushOn}>{t.notifications.pushOn}</Text>;
  if (status === 'unavailable') return <Text style={styles.hint}>{t.notifications.pushUnavailable}</Text>;

  return (
    <View style={styles.pushCard}>
      <View style={styles.flex}>
        <Text style={styles.bold}>📲 {t.notifications.pushTitle}</Text>
        <Text style={styles.muted}>{status === 'denied' ? t.notifications.pushDenied : t.notifications.pushText}</Text>
        {error && <Text style={styles.error}>{error}</Text>}
      </View>
      {status === 'off' && (
        <Pressable onPress={onEnable} disabled={busy} style={styles.pushButton}>
          {busy ? <ActivityIndicator color="#fff" /> : <Text style={styles.pushButtonText}>{t.notifications.pushEnable}</Text>}
        </Pressable>
      )}
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { padding: 16, gap: 8, paddingBottom: 40 },
  header: { gap: 10, marginBottom: 4 },
  flex: { flex: 1 },
  text: { fontSize: 15, color: colors.text },
  bold: { fontSize: 15, fontWeight: '700', color: colors.text },
  muted: { fontSize: 13, color: colors.muted },
  hint: { fontSize: 12, color: colors.muted },
  error: { fontSize: 13, color: colors.danger },
  link: { fontSize: 14, fontWeight: '700', color: colors.primaryDark },
  markAll: { alignSelf: 'flex-end' },
  item: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
    padding: 12,
    borderRadius: 12,
    backgroundColor: colors.card,
  },
  itemUnread: { borderLeftWidth: 4, borderLeftColor: colors.primary },
  emoji: { fontSize: 22 },
  dot: { width: 10, height: 10, borderRadius: 5, backgroundColor: colors.primary },
  pushOn: { fontSize: 13, color: colors.primaryDark, fontWeight: '600' },
  pushCard: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
    padding: 12,
    borderRadius: 12,
    borderWidth: 1,
    borderColor: colors.border,
  },
  pushButton: { backgroundColor: colors.primary, borderRadius: 18, paddingHorizontal: 16, paddingVertical: 8 },
  pushButtonText: { color: '#fff', fontWeight: '700', fontSize: 15 },
}));

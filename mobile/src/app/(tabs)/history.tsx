import { router, useFocusEffect } from 'expo-router';
import { useCallback, useRef } from 'react';
import { ActivityIndicator, Alert, FlatList, Pressable, RefreshControl, Text, View } from 'react-native';

import { ComingSoon } from '@/components/ComingSoon';
import { ForYouStrip } from '@/components/ForYouStrip';
import { AccountCard } from '@/components/history/AccountCard';
import { StatsCard } from '@/components/history/StatsCard';
import { styles } from '@/components/history/styles';
import { OfflineSection, SavedTrails } from '@/components/history/TrailStrips';
import { StartedLongTrails, UpcomingWalks } from '@/components/history/Upcoming';
import { ImportGpxLink, TrailRow } from '@/components/history/WalkList';
import { useAuth } from '@/features/auth/store';
import { inbox } from '@/features/notifications/store';
import { favorites } from '@/features/favorites/store';
import { myLists } from '@/features/lists/store';
import { schedule } from '@/features/schedule/store';
import { useMyHistory } from '@/features/history/useMyHistory';
import type { TrailSummary } from '@/lib/api';
import { showTrailOnMap } from '@/lib/navigation';
import { t, useLanguage } from '@/lib/i18n';
import { colors, useThemeScheme } from '@/lib/theme';

export default function HistoryScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const session = useAuth();
  const userId = session.status === 'signedIn' ? session.user.id : null;
  const history = useMyHistory(userId);

  // Sekmeye dönüldüğünde tazele (ör. az önce yeni rota kaydedildi). İlk açılışta hook zaten yüklüyor.
  const firstFocus = useRef(true);
  const { reload } = history;
  useFocusEffect(
    useCallback(() => {
      if (firstFocus.current) firstFocus.current = false;
      else {
        void reload();
        void favorites.reloadList(); // haritada yıldız eklenip çıkarılmış olabilir
        void myLists.reload();
      }
      void inbox.refreshCount(); // zil ve sekme rozeti
    }, [reload]),
  );

  if (session.status !== 'signedIn') {
    return (
      <View style={styles.container}>
        <AccountCard />
        <UpcomingWalks accountId={null} />
        <OfflineSection />
        <ComingSoon
          emoji="📊"
          title={t.history.comingSoonTitle}
          text={t.history.comingSoonText}
        />
      </View>
    );
  }

  /** Basılı tutunca: düzenle ya da sil. */
  function showActions(trail: TrailSummary) {
    Alert.alert(trail.title, undefined, [
      { text: t.common.cancel, style: 'cancel' },
      { text: t.common.delete, style: 'destructive', onPress: () => confirmDelete(trail) },
      { text: t.common.edit, onPress: () => router.push({ pathname: '/edit-trail', params: { id: trail.id } }) },
    ]);
  }

  function confirmDelete(trail: TrailSummary) {
    Alert.alert(t.history.deleteTitle, t.history.deleteBody(trail.title), [
      { text: t.common.cancel, style: 'cancel' },
      {
        text: t.common.delete,
        style: 'destructive',
        onPress: () =>
          history
            .remove(trail.id)
            .then(() => schedule.remove(userId, trail.id)) // planı varsa hatırlatması da gitsin
            .catch((e: Error) => Alert.alert(t.common.deleteFailed, e.message)),
      },
    ]);
  }

  return (
    <FlatList
      style={styles.container}
      contentContainerStyle={styles.listContent}
      data={history.trails}
      keyExtractor={(item) => item.id}
      renderItem={({ item }) => (
        <TrailRow trail={item} onPress={() => showTrailOnMap(item.id)} onLongPress={() => showActions(item)} />
      )}
      refreshControl={
        <RefreshControl
          refreshing={history.refreshing}
          onRefresh={() => {
            void history.reload();
            void favorites.reloadList();
            void myLists.reload();
          }}
          colors={[colors.primary]}
        />
      }
      onEndReached={() => void history.loadMore()}
      onEndReachedThreshold={0.5}
      ListHeaderComponent={
        <>
          <AccountCard />
          {history.error && (
            <Pressable onPress={() => void history.reload()} style={styles.errorBox}>
              <Text style={styles.errorText}>{history.error}</Text>
              <Text style={styles.retry}>{t.common.retry}</Text>
            </Pressable>
          )}
          <UpcomingWalks accountId={userId} />
          {history.stats && userId && <StatsCard stats={history.stats} accountId={userId} />}
          {userId && <StartedLongTrails key={userId} />}
          {userId && <ForYouStrip accountId={userId} />}
          {userId && <SavedTrails accountId={userId} planned={history.planned} onLongPressPlanned={showActions} />}
          {history.status === 'ready' && (
            <View style={styles.sectionHeader}>
              <View style={styles.sectionRow}>
                <Text style={styles.sectionTitle}>{t.history.myWalks(history.total)}</Text>
                <ImportGpxLink onImported={() => void history.reload()} />
              </View>
              {history.total > 0 && <Text style={styles.hint}>{t.history.myWalksHint}</Text>}
            </View>
          )}
        </>
      }
      ListEmptyComponent={
        history.status === 'loading' ? (
          <ActivityIndicator style={styles.loading} color={colors.primary} />
        ) : history.status === 'ready' ? (
          <View style={styles.empty}>
            <Text style={styles.emptyEmoji}>🥾</Text>
            <Text style={styles.emptyText}>{t.history.empty}</Text>
          </View>
        ) : undefined
      }
      ListFooterComponent={
        history.loadingMore ? <ActivityIndicator style={styles.loading} color={colors.primary} /> : undefined
      }
    />
  );
}

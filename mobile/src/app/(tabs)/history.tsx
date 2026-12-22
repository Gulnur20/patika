import { router, useFocusEffect } from 'expo-router';
import { useCallback, useRef } from 'react';
import { ActivityIndicator, Alert, FlatList, Pressable, RefreshControl, Text, View } from 'react-native';

import { ComingSoon } from '@/components/ComingSoon';
import { ForYouStrip } from '@/components/ForYouStrip';
import { AccountCard, FooterLinks } from '@/components/history/AccountCard';
import { StatsCard } from '@/components/history/StatsCard';
import { styles } from '@/components/history/styles';
import { FavoritesStrip, ListsStrip, OfflineStrip, PlannedStrip } from '@/components/history/TrailStrips';
import { ImportGpxButton, TrailRow } from '@/components/history/WalkList';
import { useAuth } from '@/features/auth/store';
import { inbox } from '@/features/notifications/store';
import { favorites } from '@/features/favorites/store';
import { myLists } from '@/features/lists/store';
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
        <OfflineStrip hideWhenEmpty />
        <ComingSoon
          emoji="📊"
          title={t.history.comingSoonTitle}
          text={t.history.comingSoonText}
        />
        <FooterLinks />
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
          history.remove(trail.id).catch((e: Error) => Alert.alert(t.common.deleteFailed, e.message)),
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
          {history.stats && <StatsCard stats={history.stats} />}
          {userId && <ForYouStrip accountId={userId} />}
          <ImportGpxButton onImported={() => void history.reload()} />
          <PlannedStrip trails={history.planned} onLongPress={showActions} />
          <FavoritesStrip accountId={userId} />
          <ListsStrip accountId={userId} />
          <OfflineStrip />
          {history.status === 'ready' && history.total > 0 && (
            <View style={styles.sectionHeader}>
              <Text style={styles.sectionTitle}>{t.history.myWalks(history.total)}</Text>
              <Text style={styles.hint}>{t.history.myWalksHint}</Text>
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
        history.loadingMore ? <ActivityIndicator style={styles.loading} color={colors.primary} /> : <FooterLinks />
      }
    />
  );
}

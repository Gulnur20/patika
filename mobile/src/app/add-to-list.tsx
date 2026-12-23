import { router, useFocusEffect, useLocalSearchParams } from 'expo-router';
import { useCallback, useState } from 'react';
import { ActivityIndicator, Alert, FlatList, Pressable, StyleSheet, Text, View } from 'react-native';

import { myLists } from '@/features/lists/store';
import { api, type TrailList } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { colors, shadow, themed, useThemeScheme } from '@/lib/theme';

type State = { status: 'loading' } | { status: 'error'; message: string } | { status: 'done'; lists: TrailList[] };

/**
 * Listeye ekle: rota kartındaki "＋ Liste" ile açılır. Her listenin yanında ✓ varsa rota o listede;
 * dokununca eklenir ya da çıkarılır. Altta "Yeni liste" (oluşturup rotayı hemen ekler).
 */
export default function AddToListScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const { trailId, title } = useLocalSearchParams<{ trailId: string; title?: string }>();
  const [state, setState] = useState<State>({ status: 'loading' });
  const [busy, setBusy] = useState<string | null>(null); // değişen listenin id'si

  // "Yeni liste" ekranından dönünce yeni liste de görünsün diye her odaklanmada tazele.
  useFocusEffect(
    useCallback(() => {
      let cancelled = false;
      api
        .listMyLists(trailId)
        .then((lists) => !cancelled && setState({ status: 'done', lists }))
        .catch((e: Error) => !cancelled && setState({ status: 'error', message: e.message }));
      return () => {
        cancelled = true;
      };
    }, [trailId]),
  );

  async function toggle(list: TrailList) {
    if (state.status !== 'done') return;
    const add = !list.containsTrail;
    const update = (contains: boolean, delta: number) =>
      setState((s) =>
        s.status === 'done'
          ? {
              ...s,
              lists: s.lists.map((l) =>
                l.id === list.id ? { ...l, containsTrail: contains, trailCount: l.trailCount + delta } : l,
              ),
            }
          : s,
      );
    setBusy(list.id);
    update(add, add ? 1 : -1); // hemen göster, olmazsa geri al
    try {
      await (add ? api.addTrailToList(list.id, trailId) : api.removeTrailFromList(list.id, trailId));
      void myLists.reload();
    } catch (e) {
      update(!add, 0);
      Alert.alert(t.lists.saveFailed, e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(null);
    }
  }

  return (
    <FlatList
      style={styles.container}
      contentContainerStyle={styles.content}
      data={state.status === 'done' ? state.lists : []}
      keyExtractor={(l) => l.id}
      ListHeaderComponent={
        <>
          {title ? (
            <Text style={styles.trailTitle} numberOfLines={2}>
              {title}
            </Text>
          ) : null}
          {state.status === 'loading' && <ActivityIndicator color={colors.primary} style={styles.loading} />}
          {state.status === 'error' && <Text style={styles.error}>{state.message}</Text>}
          {state.status === 'done' && state.lists.length === 0 && <Text style={styles.muted}>{t.lists.noneYet}</Text>}
        </>
      }
      renderItem={({ item }) => (
        <Pressable
          onPress={() => void toggle(item)}
          disabled={busy !== null}
          style={({ pressed }) => [styles.row, pressed && { opacity: 0.7 }]}
          accessibilityRole="checkbox"
          accessibilityState={{ checked: item.containsTrail === true }}
        >
          <View style={[styles.check, item.containsTrail && styles.checkOn]}>
            {busy === item.id ? (
              <ActivityIndicator size="small" color={item.containsTrail ? '#fff' : colors.primary} />
            ) : (
              <Text style={styles.checkText}>{item.containsTrail ? '✓' : ''}</Text>
            )}
          </View>
          <View style={styles.flex}>
            <Text style={styles.listTitle} numberOfLines={1}>
              {item.title}
            </Text>
            <Text style={styles.muted}>
              {t.lists.trailCount(item.trailCount)}
              {item.isPublic ? '' : ` · 🔒 ${t.common.private}`}
            </Text>
          </View>
        </Pressable>
      )}
      ListFooterComponent={
        state.status === 'done' ? (
          <Pressable
            onPress={() => router.push({ pathname: '/edit-list', params: { trailId } })}
            style={({ pressed }) => [styles.newButton, pressed && { opacity: 0.7 }]}
            accessibilityRole="button"
          >
            <Text style={styles.newText}>＋ {t.lists.newList}</Text>
          </Pressable>
        ) : undefined
      }
    />
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { padding: 16, gap: 8 },
  trailTitle: { fontSize: 18, fontWeight: '700', color: colors.text, marginBottom: 8 },
  loading: { marginTop: 24 },
  error: { fontSize: 14, color: colors.warning },
  muted: { fontSize: 13, color: colors.muted },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
    padding: 14,
    borderRadius: 14,
    backgroundColor: colors.card,
    ...shadow(1),
  },
  check: {
    width: 28,
    height: 28,
    borderRadius: 8,
    borderWidth: 2,
    borderColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
  },
  checkOn: { backgroundColor: colors.primary },
  checkText: { color: '#fff', fontSize: 16, fontWeight: '700' },
  flex: { flex: 1 },
  listTitle: { fontSize: 16, fontWeight: '700', color: colors.text },
  newButton: {
    marginTop: 8,
    height: 48,
    borderRadius: 24,
    borderWidth: 1,
    borderColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
  },
  newText: { fontSize: 16, fontWeight: '700', color: colors.primaryDark },
}));

import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useState } from 'react';
import {
  ActivityIndicator,
  Alert,
  FlatList,
  Image,
  Pressable,
  StyleSheet,
  Text,
  useWindowDimensions,
  View,
} from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { photoStore, useTrailPhotos } from '@/features/photos/store';
import { api, photoSource, type TrailPhoto } from '@/lib/api';
import { locale, t, useLanguage } from '@/lib/i18n';
import { openProfile } from '@/lib/navigation';

/** Tam ekran fotoğraflar: sağa sola kaydırarak gezilir. Ekleyen ya da rotanın sahibi silebilir. */
export default function PhotosScreen() {
  useLanguage(); // dil değişince yeniden çizilsin (bkz. lib/i18n.ts)
  const params = useLocalSearchParams<{ trailId: string; index?: string }>();
  const { width, height } = useWindowDimensions();
  const insets = useSafeAreaInsets();
  const state = useTrailPhotos(params.trailId, { refresh: false }); // kart az önce yükledi
  const photos = state?.status === 'done' ? state.photos : [];

  const [index, setIndex] = useState(() => Number(params.index ?? 0) || 0);
  const [deleting, setDeleting] = useState(false);
  const current: TrailPhoto | undefined = photos[Math.min(index, photos.length - 1)];

  // Son fotoğraf da silinince görüntüleyicide bakacak bir şey kalmadı.
  useEffect(() => {
    if (state?.status === 'done' && photos.length === 0) router.back();
  }, [state, photos.length]);

  function confirmDelete() {
    if (!current) return;
    Alert.alert(t.photos.deleteTitle, t.photos.deleteBody, [
      { text: t.common.cancel, style: 'cancel' },
      {
        text: t.common.delete,
        style: 'destructive',
        onPress: async () => {
          setDeleting(true);
          try {
            await api.deletePhoto(current.id);
            photoStore.removed(params.trailId, current.id);
            setIndex((i) => Math.max(0, Math.min(i, photos.length - 2)));
          } catch (e) {
            Alert.alert(t.common.deleteFailed, e instanceof Error ? e.message : String(e));
          } finally {
            setDeleting(false);
          }
        },
      },
    ]);
  }

  return (
    <View style={styles.container}>
      {photos.length === 0 ? (
        <ActivityIndicator style={styles.spinner} color="#fff" />
      ) : (
        <FlatList
          data={photos}
          keyExtractor={(p) => p.id}
          horizontal
          pagingEnabled
          showsHorizontalScrollIndicator={false}
          initialScrollIndex={Math.min(index, Math.max(0, photos.length - 1))}
          getItemLayout={(_, i) => ({ length: width, offset: width * i, index: i })}
          onMomentumScrollEnd={(e) => setIndex(Math.round(e.nativeEvent.contentOffset.x / width))}
          renderItem={({ item }) => <FullPhoto photo={item} width={width} height={height} />}
        />
      )}

      <View style={[styles.bar, { paddingTop: insets.top + 8 }]}>
        <Pressable onPress={() => router.back()} hitSlop={12} accessibilityLabel={t.common.close}>
          <Text style={styles.icon}>✕</Text>
        </Pressable>
        <View style={styles.caption}>
          {photos.length > 0 && (
            <Text style={styles.counter}>
              {Math.min(index, photos.length - 1) + 1} / {photos.length}
            </Text>
          )}
          {current && (
            <Text
              style={styles.date}
              numberOfLines={1}
              onPress={() => openProfile(current.userName)}
              accessibilityRole="link"
              accessibilityLabel={t.profile.openA11y(current.userName)}
            >
              📷 {current.userName}
              {current.takenAt ? ` · ${formatTakenAt(current.takenAt)}` : ''}
            </Text>
          )}
        </View>
        {current?.canDelete ? (
          <Pressable onPress={confirmDelete} disabled={deleting} hitSlop={12} accessibilityLabel={t.photos.deleteA11y}>
            {deleting ? <ActivityIndicator color="#fff" /> : <Text style={styles.icon}>🗑</Text>}
          </Pressable>
        ) : (
          <View style={{ width: 24 }} />
        )}
      </View>
    </View>
  );
}

function FullPhoto({ photo, width, height }: { photo: TrailPhoto; width: number; height: number }) {
  const [loading, setLoading] = useState(true);
  return (
    <View style={{ width, height, justifyContent: 'center' }}>
      {/* Önce küçük önizleme (zaten indirilmiş, anında görünür), büyüğü gelince üstüne biner. */}
      <Image
        source={photoSource(photo.thumbnailUrl)}
        style={StyleSheet.absoluteFill}
        resizeMode="contain"
        blurRadius={2}
      />
      <Image
        source={photoSource(photo.imageUrl)}
        style={StyleSheet.absoluteFill}
        resizeMode="contain"
        onLoadEnd={() => setLoading(false)}
      />
      {loading && <ActivityIndicator style={styles.spinner} color="#fff" />}
    </View>
  );
}

function formatTakenAt(iso: string) {
  return new Date(iso).toLocaleString(locale(), {
    day: 'numeric',
    month: 'long',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  });
}

const styles = StyleSheet.create({
  container: { flex: 1, backgroundColor: '#000' },
  bar: {
    position: 'absolute',
    left: 0,
    right: 0,
    top: 0,
    flexDirection: 'row',
    alignItems: 'center',
    paddingHorizontal: 16,
    paddingBottom: 10,
    backgroundColor: 'rgba(0,0,0,0.45)',
  },
  caption: { flex: 1, alignItems: 'center' },
  counter: { color: '#fff', fontSize: 15, fontWeight: '700' },
  date: { color: '#ddd', fontSize: 12, marginTop: 2 },
  icon: { color: '#fff', fontSize: 22, width: 24, textAlign: 'center' },
  spinner: { position: 'absolute', alignSelf: 'center', top: '50%' },
});

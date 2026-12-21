import { useState } from 'react';
import { ActivityIndicator, Alert, Image, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';

import { pickAndAddPhotos, type AddPhotosResult } from '@/features/photos/addPhotos';
import type { PhotosState } from '@/features/photos/store';
import { photoSource } from '@/lib/api';
import { t } from '@/lib/i18n';
import { colors, themed } from '@/lib/theme';

const SIZE = 64;

type Props = {
  trailId: string;
  state: PhotosState | null;
  /** Giriş yapılmışsa "+ Fotoğraf" düğmesi görünür: herkes gördüğü rotaya fotoğraf ekleyebilir. */
  canAdd: boolean;
  onOpen: (index: number) => void;
};

/** Rota kartında yatay küçük fotoğraf şeridi. Fotoğraf yoksa ve eklenemiyorsa hiç yer kaplamaz. */
export function PhotoStrip({ trailId, state, canAdd, onOpen }: Props) {
  const [progress, setProgress] = useState<{ done: number; total: number } | null>(null);

  const photos = state?.status === 'done' ? state.photos : [];
  if (!canAdd && photos.length === 0) return null;

  async function add() {
    try {
      const result = await pickAndAddPhotos(trailId, (done, total) => setProgress({ done, total }));
      if (result) report(result);
    } catch (e) {
      Alert.alert(t.photos.addFailed, e instanceof Error ? e.message : String(e));
    } finally {
      setProgress(null);
    }
  }

  return (
    <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.row}>
      {photos.map((photo, index) => (
        <Pressable
          key={photo.id}
          onPress={() => onOpen(index)}
          accessibilityRole="imagebutton"
          accessibilityLabel={t.photos.photoA11y(index + 1, photos.length)}
        >
          <Image source={photoSource(photo.thumbnailUrl)} style={styles.thumb} />
          {photo.latitude != null && <Text style={styles.pin}>📍</Text>}
        </Pressable>
      ))}

      {canAdd && (
        <Pressable
          onPress={add}
          disabled={progress != null}
          style={[styles.thumb, styles.add]}
          accessibilityRole="button"
          accessibilityLabel={t.photos.addA11y}
        >
          {progress ? (
            <>
              <ActivityIndicator size="small" color={colors.primary} />
              <Text style={styles.addText}>
                {progress.done}/{progress.total}
              </Text>
            </>
          ) : (
            <>
              <Text style={styles.plus}>＋</Text>
              <Text style={styles.addText}>{t.photos.add}</Text>
            </>
          )}
        </Pressable>
      )}

      {state?.status === 'loading' && photos.length === 0 && (
        <View style={[styles.thumb, styles.add]}>
          <ActivityIndicator size="small" color={colors.muted} />
        </View>
      )}
    </ScrollView>
  );
}

/** Her şey yolundaysa sessiz kal (fotoğraflar zaten şeritte); sadece sorun ya da eksik varsa söyle. */
function report({ added, withoutLocation, errors }: AddPhotosResult) {
  const lines: string[] = [];
  if (errors.length) lines.push(...errors);
  if (withoutLocation > 0) {
    lines.push(
      // Konum ya fotoğraftan ya da çekilme saatinden (yürüyüşün o anındaki yer) bulunuyor.
      t.photos.withoutLocation(withoutLocation),
    );
  }
  if (lines.length) Alert.alert(added ? t.photos.added(added) : t.photos.addFailed, lines.join('\n\n'));
}

const styles = themed(() => StyleSheet.create({
  row: { gap: 8, paddingVertical: 2 },
  thumb: { width: SIZE, height: SIZE, borderRadius: 10, backgroundColor: colors.border },
  // Konumu olan fotoğraf haritada da işaretli: küçük bir rozet.
  pin: { position: 'absolute', right: 2, bottom: 0, fontSize: 12 },
  add: {
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: colors.background,
    borderWidth: 1,
    borderColor: colors.border,
    borderStyle: 'dashed',
  },
  plus: { fontSize: 20, color: colors.primaryDark, lineHeight: 22 },
  addText: { fontSize: 11, fontWeight: '600', color: colors.primaryDark, marginTop: 2 },
}));

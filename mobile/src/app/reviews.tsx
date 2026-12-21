import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useState } from 'react';
import {
  ActivityIndicator,
  Alert,
  FlatList,
  KeyboardAvoidingView,
  Pressable,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';

import { Stars } from '@/components/Stars';
import { useAuth } from '@/features/auth/store';
import { reviews, useReviews } from '@/features/reviews/store';
import { ApiError, type TrailReview } from '@/lib/api';
import { colors, themed, useThemeScheme } from '@/lib/theme';

const MAX_TEXT = 1000; // sunucudaki sınırla aynı

/**
 * Rotanın yorumları: ortalama, kendi yorumunu yazma/düzenleme/silme ve diğer yürüyüşçülerin yorumları.
 * Haritadaki rota kartından açılır. Kendi rotanı değerlendiremezsin (sadece okursun).
 */
export default function ReviewsScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  const { trailId, title, mine } = useLocalSearchParams<{ trailId: string; title?: string; mine?: string }>();
  const state = useReviews(trailId);
  const session = useAuth();

  // Ekran her açıldığında güncel liste (başkaları bu arada yazmış olabilir).
  useEffect(() => {
    void reviews.reload(trailId);
  }, [trailId]);

  const header = (
    <View>
      {title ? (
        <Text style={styles.trailTitle} numberOfLines={2}>
          {title}
        </Text>
      ) : null}
      {state?.status === 'done' && (
        <View style={styles.summary}>
          {state.averageRating != null ? (
            <>
              <Text style={styles.average}>{state.averageRating.toFixed(1).replace('.', ',')}</Text>
              <View>
                <Stars value={state.averageRating} size={20} />
                <Text style={styles.muted}>{state.reviewCount} yorum</Text>
              </View>
            </>
          ) : (
            <Text style={styles.muted}>Henüz yorum yok.</Text>
          )}
        </View>
      )}

      {mine === '1' ? (
        <Text style={[styles.card, styles.muted]}>Bu senin rotan: başkalarının yorumlarını okuyabilirsin.</Text>
      ) : session.status !== 'signedIn' ? (
        <View style={[styles.card, styles.signInRow]}>
          <Text style={[styles.muted, styles.flex]}>Yorum yazmak için giriş yap.</Text>
          <Pressable onPress={() => router.push('/login')} style={styles.primaryButton}>
            <Text style={styles.primaryText}>Giriş yap</Text>
          </Pressable>
        </View>
      ) : state?.status === 'done' ? (
        <ReviewForm key={state.myReview?.updatedAt ?? 'new'} trailId={trailId} existing={state.myReview} />
      ) : null}

      {state?.status === 'done' && state.items.length > 0 && <Text style={styles.sectionTitle}>Yorumlar</Text>}
    </View>
  );

  return (
    <KeyboardAvoidingView style={styles.container} behavior="padding">
      <FlatList
        contentContainerStyle={styles.content}
        data={state?.status === 'done' ? state.items : []}
        keyExtractor={(r) => r.id}
        renderItem={({ item }) => <ReviewRow review={item} />}
        ListHeaderComponent={header}
        keyboardShouldPersistTaps="handled"
        onEndReached={() => void reviews.loadMore(trailId)}
        onEndReachedThreshold={0.5}
        ListEmptyComponent={
          state?.status === 'loading' ? (
            <ActivityIndicator style={styles.loading} color={colors.primary} />
          ) : state?.status === 'error' ? (
            <Pressable onPress={() => void reviews.reload(trailId)} style={styles.card}>
              <Text style={styles.error}>{state.message}</Text>
              <Text style={styles.retry}>Tekrar dene</Text>
            </Pressable>
          ) : undefined
        }
        ListFooterComponent={
          state?.status === 'done' && state.loadingMore ? (
            <ActivityIndicator style={styles.loading} color={colors.primary} />
          ) : undefined
        }
      />
    </KeyboardAvoidingView>
  );
}

/** Kendi yorumum: yıldız seç, istersen yaz, kaydet. Varsa düzenlenir ve silinebilir. */
function ReviewForm({ trailId, existing }: { trailId: string; existing: TrailReview | null }) {
  const [rating, setRating] = useState(existing?.rating ?? 0);
  const [text, setText] = useState(existing?.text ?? '');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const changed = rating !== (existing?.rating ?? 0) || text.trim() !== (existing?.text ?? '');

  async function save() {
    if (rating === 0) {
      setError('Önce yıldızlardan birini seç.');
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await reviews.save(trailId, rating, text);
    } catch (e) {
      const fields = e instanceof ApiError ? Object.values(e.fields).flat() : [];
      setError(fields.length ? fields.join('\n') : e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  function confirmDelete() {
    Alert.alert('Yorumun silinsin mi?', undefined, [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: 'Sil',
        style: 'destructive',
        onPress: () => {
          setBusy(true);
          reviews
            .remove(trailId)
            .catch((e: Error) => Alert.alert('Silinemedi', e.message))
            .finally(() => setBusy(false));
        },
      },
    ]);
  }

  return (
    <View style={styles.card}>
      <Text style={styles.formTitle}>{existing ? 'Yorumun' : 'Bu rotayı yürüdün mü?'}</Text>
      <Stars value={rating} size={32} onChange={setRating} />
      <TextInput
        style={styles.input}
        value={text}
        onChangeText={setText}
        placeholder="Patika nasıldı? İşaretler, su, çamur, manzara… (isteğe bağlı)"
        placeholderTextColor={colors.muted}
        multiline
        maxLength={MAX_TEXT}
        textAlignVertical="top"
      />
      {text.length > MAX_TEXT - 100 && (
        <Text style={styles.counter}>
          {text.length}/{MAX_TEXT}
        </Text>
      )}
      {error && <Text style={styles.error}>{error}</Text>}
      <View style={styles.formButtons}>
        {existing && (
          <Pressable onPress={confirmDelete} disabled={busy} hitSlop={8}>
            <Text style={styles.delete}>Sil</Text>
          </Pressable>
        )}
        <View style={styles.flex} />
        <Pressable
          onPress={save}
          disabled={busy || !changed}
          style={[styles.primaryButton, (busy || !changed) && styles.disabled]}
          accessibilityRole="button"
        >
          {busy ? <ActivityIndicator color="#fff" size="small" /> : <Text style={styles.primaryText}>Kaydet</Text>}
        </Pressable>
      </View>
    </View>
  );
}

function ReviewRow({ review }: { review: TrailReview }) {
  const edited = review.updatedAt !== review.createdAt;
  return (
    <View style={styles.row}>
      <View style={styles.rowHeader}>
        <Text style={styles.userName}>
          {review.userName}
          {review.isMine ? ' (sen)' : ''}
        </Text>
        <Stars value={review.rating} size={14} />
      </View>
      {review.text ? <Text style={styles.text}>{review.text}</Text> : null}
      <Text style={styles.date}>
        {new Date(review.updatedAt).toLocaleDateString('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' })}
        {edited ? ' · düzenlendi' : ''}
      </Text>
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { padding: 16, paddingBottom: 32 },
  flex: { flex: 1 },
  trailTitle: { fontSize: 20, fontWeight: '700', color: colors.text },
  summary: { flexDirection: 'row', alignItems: 'center', gap: 12, marginTop: 8 },
  average: { fontSize: 36, fontWeight: '800', color: colors.text },
  muted: { fontSize: 14, color: colors.muted },
  card: { marginTop: 16, padding: 14, borderRadius: 16, backgroundColor: colors.card, elevation: 2, gap: 10 },
  signInRow: { flexDirection: 'row', alignItems: 'center' },
  formTitle: { fontSize: 16, fontWeight: '700', color: colors.text },
  input: {
    minHeight: 90,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: 12,
    padding: 10,
    fontSize: 15,
    color: colors.text,
  },
  counter: { fontSize: 12, color: colors.muted, textAlign: 'right' },
  formButtons: { flexDirection: 'row', alignItems: 'center' },
  primaryButton: {
    backgroundColor: colors.primary,
    borderRadius: 20,
    paddingHorizontal: 18,
    height: 40,
    minWidth: 96,
    alignItems: 'center',
    justifyContent: 'center',
  },
  primaryText: { color: '#fff', fontSize: 15, fontWeight: '700' },
  disabled: { opacity: 0.5 },
  delete: { fontSize: 15, fontWeight: '600', color: colors.danger },
  sectionTitle: { fontSize: 17, fontWeight: '700', color: colors.text, marginTop: 24, marginBottom: 4 },
  row: { paddingVertical: 12, borderBottomWidth: 1, borderBottomColor: colors.border, gap: 4 },
  rowHeader: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  userName: { fontSize: 15, fontWeight: '700', color: colors.text },
  text: { fontSize: 15, color: colors.text, lineHeight: 21 },
  date: { fontSize: 12, color: colors.muted },
  error: { fontSize: 14, color: colors.warning },
  retry: { fontSize: 14, fontWeight: '700', color: colors.primary, marginTop: 4 },
  loading: { marginTop: 32 },
}));

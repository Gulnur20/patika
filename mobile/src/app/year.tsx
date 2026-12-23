import * as Sharing from 'expo-sharing';
import { useLocalSearchParams } from 'expo-router';
import { useEffect, useRef, useState, type ComponentRef } from 'react';
import { ActivityIndicator, Alert, Pressable, ScrollView, StyleSheet, Text, useWindowDimensions, View } from 'react-native';
import { captureRef } from 'react-native-view-shot';

import { PrimaryButton } from '@/components/FormField';
import {
  ClimbSlide,
  DistanceSlide,
  HighlightsSlide,
  IntroSlide,
  MonthsSlide,
  SummarySlide,
  TimeSlide,
} from '@/components/YearSlides';
import { api, type YearReview } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { accentGradient, colors, shadow, themed, useAccent, useThemeScheme } from '@/lib/theme';

/** Paylaşılan resmin boyu (piksel), paylaşım kartıyla aynı. */
const IMAGE_PX = 1080;

type State = { status: 'loading' } | { status: 'error'; message: string } | { status: 'ready'; review: YearReview };

/**
 * "2026 özetin": yılın yürüyüşleri kaydırmalı kartlarla. Son kart resim olarak paylaşılabilir.
 * Üstteki ‹ › ile önceki yıllara bakılır.
 */
export default function YearScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const accent = useAccent();
  const params = useLocalSearchParams<{ year?: string }>();
  const [thisYear] = useState(() => new Date().getFullYear());
  const [year, setYear] = useState(() => Number(params.year) || thisYear);
  const [state, setState] = useState<State>({ status: 'loading' });
  const [page, setPage] = useState(0);
  const [busy, setBusy] = useState(false);
  const { width } = useWindowDimensions();
  const size = Math.min(width - 32, 420);
  const scrollRef = useRef<ComponentRef<typeof ScrollView>>(null);
  const summaryRef = useRef<ComponentRef<typeof View>>(null);

  useEffect(() => {
    let cancelled = false;
    api
      .getMyYear(year)
      .then((review) => !cancelled && setState({ status: 'ready', review }))
      .catch((e: Error) => !cancelled && setState({ status: 'error', message: e.message }));
    return () => {
      cancelled = true;
    };
  }, [year]);

  const review = state.status === 'ready' ? state.review : null;
  const slides = review
    ? [IntroSlide, DistanceSlide, ClimbSlide, TimeSlide, MonthsSlide, ...(review.longest ? [HighlightsSlide] : []), SummarySlide]
    : [];
  const gradient = accentGradient(accent);

  function changeYear(next: number) {
    setYear(next);
    setState({ status: 'loading' });
    setPage(0);
  }

  async function share() {
    setBusy(true);
    try {
      // Paylaşılan son kart: önce ona kaydır (ekranda çizilmiş olsun), sonra resmini çek.
      scrollRef.current?.scrollToEnd({ animated: false });
      await new Promise((resolve) => setTimeout(resolve, 250));
      const uri = await captureRef(summaryRef, { format: 'png', quality: 1, result: 'tmpfile', width: IMAGE_PX, height: IMAGE_PX });
      await Sharing.shareAsync(uri, { mimeType: 'image/png', dialogTitle: t.screens.year });
    } catch (e) {
      Alert.alert(t.share.failed, e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  return (
    <ScrollView style={styles.container} contentContainerStyle={styles.content}>
      <View style={styles.years}>
        <YearArrow label="‹" a11y={t.yearReview.previousA11y} onPress={() => changeYear(year - 1)} disabled={year <= 2000} />
        <Text style={styles.year}>{year}</Text>
        <YearArrow label="›" a11y={t.yearReview.nextA11y} onPress={() => changeYear(year + 1)} disabled={year >= thisYear} />
      </View>

      {state.status === 'loading' && <ActivityIndicator color={colors.primary} style={styles.loading} />}
      {state.status === 'error' && <Text style={styles.error}>{state.message}</Text>}
      {review && review.totals.trailCount === 0 && <Text style={styles.empty}>{t.yearReview.empty(year)}</Text>}

      {review && review.totals.trailCount > 0 && (
        <>
          <ScrollView
            key={year} // yıl değişince ilk karta dön
            ref={scrollRef}
            horizontal
            pagingEnabled
            showsHorizontalScrollIndicator={false}
            style={{ width }}
            onMomentumScrollEnd={(e) => setPage(Math.round(e.nativeEvent.contentOffset.x / width))}
          >
            {slides.map((Slide, i) => (
              <View key={i} style={[styles.page, { width }]}>
                {/* collapsable={false}: Android bu kutuyu silmesin, yoksa resmi çekilemez. */}
                <View
                  ref={i === slides.length - 1 ? summaryRef : undefined}
                  collapsable={false}
                  style={styles.cardShadow}
                >
                  <Slide review={review} size={size} colors={gradient} />
                </View>
              </View>
            ))}
          </ScrollView>

          <View style={styles.dots} accessibilityLabel={`${page + 1} / ${slides.length}`}>
            {slides.map((_, i) => (
              <View key={i} style={[styles.dot, i === page && styles.dotActive]} />
            ))}
          </View>

          <View style={{ width: size }}>
            <PrimaryButton title={t.yearReview.share} onPress={share} busy={busy} />
          </View>
        </>
      )}
    </ScrollView>
  );
}

function YearArrow({ label, a11y, onPress, disabled }: { label: string; a11y: string; onPress: () => void; disabled: boolean }) {
  return (
    <Pressable
      onPress={onPress}
      disabled={disabled}
      hitSlop={12}
      style={styles.arrow}
      accessibilityRole="button"
      accessibilityLabel={a11y}
      accessibilityState={{ disabled }}
    >
      <Text style={[styles.arrowText, disabled && styles.arrowDisabled]}>{label}</Text>
    </Pressable>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { alignItems: 'center', paddingVertical: 16, gap: 16 },
  years: { flexDirection: 'row', alignItems: 'center', gap: 20 },
  year: { fontSize: 22, fontWeight: '800', color: colors.text, fontVariant: ['tabular-nums'] },
  arrow: { width: 44, height: 44, borderRadius: 22, alignItems: 'center', justifyContent: 'center', backgroundColor: colors.card },
  arrowText: { fontSize: 26, color: colors.primaryDark, marginTop: -3 },
  arrowDisabled: { color: colors.border },
  loading: { marginTop: 40 },
  error: { fontSize: 15, color: colors.danger, textAlign: 'center', paddingHorizontal: 24 },
  empty: { fontSize: 15, color: colors.muted, textAlign: 'center', paddingHorizontal: 24, marginTop: 24 },
  page: { alignItems: 'center' },
  cardShadow: { ...shadow(4), backgroundColor: colors.card },
  dots: { flexDirection: 'row', gap: 6 },
  dot: { width: 7, height: 7, borderRadius: 4, backgroundColor: colors.border },
  dotActive: { backgroundColor: colors.primary, width: 18 },
}));

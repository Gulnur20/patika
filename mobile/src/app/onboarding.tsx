import { router } from 'expo-router';
import { useRef, useState, type ComponentRef } from 'react';
import {
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  useWindowDimensions,
  View,
  type NativeScrollEvent,
  type NativeSyntheticEvent,
} from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { Segmented } from '@/components/Segmented';
import { ThemePicker } from '@/components/ThemePicker';
import { i18n, t, useLanguage, useLanguagePreference, type LanguagePreference } from '@/lib/i18n';
import { onboarding } from '@/lib/onboarding';
import { colors, shadow, themed, useThemeScheme } from '@/lib/theme';

/**
 * İlk açılış rehberi: üç kısa sayfa (rota bul, kaydet, takip et) ve son sayfada görünüm, renk ve dil.
 * Sağa kaydırarak ya da "İleri" ile geçilir; "Atla" ve "Başla" rehberi kapatır ve bir daha göstermez.
 */
export default function OnboardingScreen() {
  useThemeScheme(); // tema ve renk son sayfada değişince bu ekran da hemen değişsin
  useLanguage();
  const { width } = useWindowDimensions();
  const insets = useSafeAreaInsets();
  const scroll = useRef<ComponentRef<typeof ScrollView>>(null);
  const [page, setPage] = useState(0);
  const languagePreference = useLanguagePreference();

  const pages = [
    { emoji: '🗺️', ...t.onboarding.discover },
    { emoji: '🥾', ...t.onboarding.record },
    { emoji: '🧭', ...t.onboarding.follow },
  ];
  const last = pages.length; // ayarlar sayfası
  const languageOptions: { value: LanguagePreference; label: string }[] = [
    { value: 'system', label: t.settings.system },
    { value: 'tr', label: 'Türkçe' },
    { value: 'en', label: 'English' },
  ];

  function finish() {
    void onboarding.markSeen();
    if (router.canGoBack()) router.back();
    else router.replace('/');
  }

  function goTo(index: number) {
    scroll.current?.scrollTo({ x: index * width, animated: true });
    setPage(index);
  }

  function onScrollEnd(e: NativeSyntheticEvent<NativeScrollEvent>) {
    setPage(Math.round(e.nativeEvent.contentOffset.x / width));
  }

  return (
    <View style={[styles.container, { paddingTop: insets.top, paddingBottom: insets.bottom + 16 }]}>
      <View style={styles.topBar}>
        {page < last && (
          <Pressable onPress={finish} hitSlop={12} accessibilityRole="button">
            <Text style={styles.skip}>{t.onboarding.skip}</Text>
          </Pressable>
        )}
      </View>

      <ScrollView
        ref={scroll}
        horizontal
        pagingEnabled
        showsHorizontalScrollIndicator={false}
        onMomentumScrollEnd={onScrollEnd}
        style={styles.flex}
      >
        {pages.map((p) => (
          <View key={p.title} style={[styles.page, { width }]}>
            <Text style={styles.emoji}>{p.emoji}</Text>
            <Text style={styles.title}>{p.title}</Text>
            {p.points.map((point) => (
              <View key={point} style={styles.pointRow}>
                <Text style={styles.bullet}>•</Text>
                <Text style={styles.point}>{point}</Text>
              </View>
            ))}
          </View>
        ))}
        <View style={[styles.page, { width }]}>
          <Text style={styles.emoji}>🎨</Text>
          <Text style={styles.title}>{t.onboarding.settingsTitle}</Text>
          <Text style={styles.subtitle}>{t.onboarding.settingsText}</Text>
          <View style={styles.settings}>
            <ThemePicker />
            <Segmented
              label={t.settings.language}
              options={languageOptions}
              value={languagePreference}
              onChange={(v) => i18n.setPreference(v)}
            />
          </View>
        </View>
      </ScrollView>

      <View style={styles.dots} accessibilityLabel={t.onboarding.pageA11y(page + 1, last + 1)}>
        {[...pages, null].map((_, i) => (
          <View key={i} style={[styles.dot, i === page && styles.dotActive]} />
        ))}
      </View>

      <Pressable
        onPress={() => (page < last ? goTo(page + 1) : finish())}
        style={({ pressed }) => [styles.button, pressed && { opacity: 0.85 }]}
        accessibilityRole="button"
      >
        <Text style={styles.buttonText}>{page < last ? t.onboarding.next : t.onboarding.start}</Text>
      </Pressable>
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  flex: { flex: 1 },
  topBar: { height: 48, alignItems: 'flex-end', justifyContent: 'center', paddingHorizontal: 20 },
  skip: { fontSize: 16, fontWeight: '600', color: colors.muted },
  page: { paddingHorizontal: 32, justifyContent: 'center', gap: 12 },
  emoji: { fontSize: 72, textAlign: 'center', marginBottom: 8 },
  title: { fontSize: 26, fontWeight: '700', color: colors.text, textAlign: 'center', marginBottom: 8 },
  subtitle: { fontSize: 16, color: colors.muted, textAlign: 'center', lineHeight: 22 },
  pointRow: { flexDirection: 'row', gap: 10 },
  bullet: { fontSize: 17, color: colors.primaryDark, fontWeight: '700' },
  point: { flex: 1, fontSize: 17, color: colors.text, lineHeight: 24 },
  settings: { marginTop: 16, gap: 16, padding: 16, borderRadius: 16, backgroundColor: colors.card, ...shadow(2) },
  dots: { flexDirection: 'row', justifyContent: 'center', gap: 8, marginVertical: 20 },
  dot: { width: 8, height: 8, borderRadius: 4, backgroundColor: colors.border },
  dotActive: { width: 22, backgroundColor: colors.primary },
  button: {
    marginHorizontal: 24,
    height: 52,
    borderRadius: 26,
    backgroundColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
  },
  buttonText: { color: colors.onPrimary, fontSize: 17, fontWeight: '700' },
}));

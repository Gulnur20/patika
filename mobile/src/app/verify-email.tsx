import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useState } from 'react';
import { Alert, KeyboardAvoidingView, Pressable, ScrollView, StyleSheet, Text } from 'react-native';

import { codeInputProps, Field, FormError, PrimaryButton, RESEND_SECONDS, useCountdown } from '@/components/FormField';
import { auth, useAuth } from '@/features/auth/store';
import { ApiError } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { colors, themed, useThemeScheme } from '@/lib/theme';

/**
 * E-postaya gelen 6 haneli kodu yazma. Kayıttan hemen sonra açılır (sent=1: kod zaten gönderildi)
 * ya da Geçmiş ekranındaki "E-posta doğrulanmadı" bağlantısından (önce "Kod gönder").
 */
export default function VerifyEmailScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const session = useAuth();
  const { sent: sentParam } = useLocalSearchParams<{ sent?: string }>();
  const [sent, setSent] = useState(sentParam === '1');
  const [code, setCode] = useState('');
  const [busy, setBusy] = useState<'send' | 'confirm' | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [codeErrors, setCodeErrors] = useState<string[] | undefined>();
  const countdown = useCountdown();
  const { start } = countdown;

  // Kayıttan geldiysek kod az önce gönderildi: hemen tekrar istenemesin.
  useEffect(() => {
    if (sentParam === '1') start(RESEND_SECONDS);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- sadece ekran açılınca
  }, []);

  if (session.status !== 'signedIn') {
    return <Text style={[styles.content, styles.muted]}>{t.verifyEmail.mustSignIn}</Text>;
  }
  if (session.user.emailConfirmed) {
    return <Text style={[styles.content, styles.text]}>{t.verifyEmail.already}</Text>;
  }
  const email = session.user.email;

  async function onSend() {
    setBusy('send');
    setError(null);
    try {
      await auth.sendVerificationCode();
      setSent(true);
      start(RESEND_SECONDS);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(null);
    }
  }

  async function onConfirm() {
    setBusy('confirm');
    setError(null);
    setCodeErrors(undefined);
    try {
      await auth.confirmEmail(code);
      router.back();
      Alert.alert(t.verifyEmail.doneTitle, t.verifyEmail.doneBody);
    } catch (e) {
      if (e instanceof ApiError && e.fields.code) setCodeErrors(e.fields.code);
      else setError(e instanceof Error ? e.message : String(e));
      setBusy(null);
    }
  }

  return (
    <KeyboardAvoidingView style={styles.container} behavior="padding">
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        <Text style={styles.emoji}>📧</Text>
        <Text style={styles.title}>{t.verifyEmail.title}</Text>
        <Text style={styles.subtitle}>{sent ? t.verifyEmail.sentTo(email) : t.verifyEmail.willSendTo(email)}</Text>

        {sent ? (
          <>
            <Field
              label={t.verifyEmail.code}
              value={code}
              onChangeText={(v) => {
                setCode(v.replace(/\D/g, ''));
                setCodeErrors(undefined);
              }}
              errors={codeErrors}
              placeholder={t.verifyEmail.codePlaceholder}
              style={styles.codeInput}
              returnKeyType="done"
              onSubmitEditing={() => code.length === 6 && !busy && onConfirm()}
              autoFocus
              {...codeInputProps}
            />
            <FormError message={error} />
            <PrimaryButton
              title={t.verifyEmail.confirm}
              onPress={onConfirm}
              disabled={code.length !== 6 || busy === 'send'}
              busy={busy === 'confirm'}
            />
            <Pressable
              onPress={onSend}
              disabled={countdown.secondsLeft > 0 || busy !== null}
              style={styles.resend}
              hitSlop={8}
            >
              <Text style={[styles.resendText, countdown.secondsLeft > 0 && styles.muted]}>
                {countdown.secondsLeft > 0 ? t.verifyEmail.resendIn(countdown.secondsLeft) : t.verifyEmail.resend}
              </Text>
            </Pressable>
            <Text style={styles.hint}>{t.verifyEmail.spamHint}</Text>
          </>
        ) : (
          <>
            <FormError message={error} />
            <PrimaryButton title={t.verifyEmail.send} onPress={onSend} busy={busy === 'send'} />
          </>
        )}
      </ScrollView>
    </KeyboardAvoidingView>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { padding: 24, gap: 14 },
  emoji: { fontSize: 48, textAlign: 'center', marginTop: 8 },
  title: { fontSize: 24, fontWeight: '700', color: colors.text, textAlign: 'center' },
  subtitle: { fontSize: 15, color: colors.muted, textAlign: 'center', marginBottom: 8 },
  text: { fontSize: 16, color: colors.text },
  muted: { fontSize: 15, color: colors.muted },
  codeInput: { fontSize: 24, letterSpacing: 8, textAlign: 'center', fontVariant: ['tabular-nums'] },
  resend: { alignItems: 'center', padding: 8 },
  resendText: { fontSize: 15, color: colors.primaryDark, fontWeight: '600' },
  hint: { fontSize: 13, color: colors.muted, textAlign: 'center' },
}));

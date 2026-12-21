import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { Alert, KeyboardAvoidingView, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';

import { codeInputProps, Field, FormError, PrimaryButton, RESEND_SECONDS, useCountdown } from '@/components/FormField';
import { auth } from '@/features/auth/store';
import { api, ApiError } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { colors, themed, useThemeScheme } from '@/lib/theme';

/**
 * Şifremi unuttum, iki adım: (1) kullanıcı adı/e-posta → kayıtlı e-postaya kod gider,
 * (2) kod + yeni şifre → şifre değişir ve giriş yapılmış olur. Giriş ekranından açılır.
 */
export default function ForgotPasswordScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const params = useLocalSearchParams<{ login?: string }>();
  const [login, setLogin] = useState(params.login ?? '');
  const [step, setStep] = useState<'request' | 'reset'>('request');
  const [code, setCode] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [busy, setBusy] = useState<'send' | 'reset' | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const countdown = useCountdown();

  function showError(e: unknown) {
    if (e instanceof ApiError && Object.keys(e.fields).length > 0) setFieldErrors(e.fields);
    else setError(e instanceof Error ? e.message : String(e));
  }

  async function onSend() {
    setBusy('send');
    setError(null);
    setFieldErrors({});
    try {
      await api.forgotPassword(login.trim());
      setStep('reset');
      countdown.start(RESEND_SECONDS);
    } catch (e) {
      showError(e);
    } finally {
      setBusy(null);
    }
  }

  async function onReset() {
    setBusy('reset');
    setError(null);
    setFieldErrors({});
    try {
      await auth.resetPassword(login.trim(), code, newPassword);
      // Giriş yapıldı: bu ekranı ve altındaki giriş ekranını kapatıp sekmelere dön.
      router.dismissAll();
      Alert.alert(t.resetPassword.doneTitle, t.resetPassword.doneBody);
    } catch (e) {
      showError(e);
      setBusy(null);
    }
  }

  return (
    <KeyboardAvoidingView style={styles.container} behavior="padding">
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        <Text style={styles.emoji}>🔑</Text>
        <Text style={styles.title}>{t.resetPassword.title}</Text>

        {step === 'request' ? (
          <>
            <Text style={styles.subtitle}>{t.resetPassword.intro}</Text>
            <Field
              label={t.auth.login}
              value={login}
              onChangeText={setLogin}
              errors={fieldErrors.login}
              autoComplete="username"
              returnKeyType="send"
              onSubmitEditing={() => login.trim() && !busy && onSend()}
            />
            <FormError message={error} />
            <PrimaryButton
              title={t.resetPassword.send}
              onPress={onSend}
              disabled={!login.trim()}
              busy={busy === 'send'}
            />
          </>
        ) : (
          <>
            <Text style={styles.subtitle}>{t.resetPassword.sentTo(login.trim())}</Text>
            <Field
              label={t.resetPassword.code}
              value={code}
              onChangeText={(v) => setCode(v.replace(/\D/g, ''))}
              errors={fieldErrors.code}
              placeholder={t.verifyEmail.codePlaceholder}
              style={styles.codeInput}
              autoFocus
              {...codeInputProps}
            />
            <Field
              label={t.resetPassword.newPassword}
              value={newPassword}
              onChangeText={setNewPassword}
              errors={fieldErrors.newPassword}
              secureTextEntry
              autoComplete="new-password"
              placeholder={t.auth.passwordPlaceholder}
              returnKeyType="done"
              onSubmitEditing={() => code.length === 6 && newPassword && !busy && onReset()}
            />
            <FormError message={error} />
            <PrimaryButton
              title={t.resetPassword.change}
              onPress={onReset}
              disabled={code.length !== 6 || !newPassword || busy === 'send'}
              busy={busy === 'reset'}
            />
            <View style={styles.links}>
              <Pressable
                onPress={onSend}
                disabled={countdown.secondsLeft > 0 || busy !== null}
                hitSlop={8}
              >
                <Text style={[styles.link, countdown.secondsLeft > 0 && styles.muted]}>
                  {countdown.secondsLeft > 0 ? t.resetPassword.resendIn(countdown.secondsLeft) : t.resetPassword.resend}
                </Text>
              </Pressable>
              <Pressable
                onPress={() => {
                  setStep('request');
                  setCode('');
                  setError(null);
                  setFieldErrors({});
                }}
                disabled={busy !== null}
                hitSlop={8}
              >
                <Text style={styles.link}>{t.resetPassword.otherAccount}</Text>
              </Pressable>
            </View>
            <Text style={styles.hint}>{t.verifyEmail.spamHint}</Text>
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
  muted: { color: colors.muted },
  codeInput: { fontSize: 24, letterSpacing: 8, textAlign: 'center', fontVariant: ['tabular-nums'] },
  links: { flexDirection: 'row', justifyContent: 'space-between', paddingVertical: 8 },
  link: { fontSize: 15, color: colors.primaryDark, fontWeight: '600' },
  hint: { fontSize: 13, color: colors.muted, textAlign: 'center' },
}));

import assert from 'node:assert/strict';
import { test } from 'node:test';

import { en } from '../../i18n/en.ts';
import { tr } from '../../i18n/tr.ts';
import { notificationText } from './notificationText.ts';

const base = {
  id: '1', trailId: 't', trailTitle: 'Karia Yolu', trailIsMine: true, actorUserName: 'ayse',
  rating: null, conditionType: null, count: 1, createdAt: '2026-12-21T10:00:00Z', isRead: false,
};
const label = (strings) => (type) => strings.conditions.types[type];

test('yorum ve fotoğraf', () => {
  const review = { ...base, type: 'Review', rating: 4 };
  assert.equal(notificationText(review, tr.notifications, label(tr)), 'ayse “Karia Yolu” rotana 4 yıldız verdi');
  assert.equal(notificationText(review, en.notifications, label(en)), 'ayse gave your trail “Karia Yolu” 4 stars');

  const photos = { ...base, type: 'Photo', count: 3 };
  assert.equal(notificationText(photos, tr.notifications, label(tr)), 'ayse “Karia Yolu” rotana 3 fotoğraf ekledi');
  assert.equal(notificationText({ ...photos, count: 1 }, en.notifications, label(en)), 'ayse added a photo to your trail “Karia Yolu”');
  assert.equal(notificationText(photos, en.notifications, label(en)), 'ayse added 3 photos to your trail “Karia Yolu”');
});

test('yol durumu: kendi rotam ya da favori rotam', () => {
  const closed = { ...base, type: 'Condition', conditionType: 'Closed' };
  assert.equal(notificationText(closed, tr.notifications, label(tr)), 'ayse “Karia Yolu” rotan için bildirdi: Yol kapalı');
  assert.equal(
    notificationText({ ...closed, trailIsMine: false }, tr.notifications, label(tr)),
    'ayse favori rotan “Karia Yolu” için bildirdi: Yol kapalı',
  );
  assert.equal(
    notificationText({ ...closed, trailIsMine: false }, en.notifications, label(en)),
    'ayse reported on your favorite trail “Karia Yolu”: Trail closed',
  );
});

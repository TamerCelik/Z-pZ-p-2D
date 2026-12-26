-- ============================================================================
-- SKYBOUND v1.1 — Supabase Coin Sync + Admin User Reset Migration (v3)
-- Supabase Dashboard -> SQL Editor'da tamamını tek seferde çalıştırın.
-- ============================================================================

-- 1) Oyuncu tablosuna coin ve bonus_coins sütunlarını ekle
ALTER TABLE public.zipzip_players
  ADD COLUMN IF NOT EXISTS coins integer NOT NULL DEFAULT 0,
  ADD COLUMN IF NOT EXISTS bonus_coins integer NOT NULL DEFAULT 0;

-- 2) Delta-güvenli coin senkronizasyonu + silinen kullanıcıyı yeni rastgele isimle sıfırlama RPC'si
CREATE OR REPLACE FUNCTION public.rpc_sync_player_v3(
  p_device_secret text,
  p_default_username text,
  p_easy_score integer,
  p_hard_score integer,
  p_character_id text,
  p_local_coins integer DEFAULT 0,
  p_last_synced_coins integer DEFAULT -1,
  p_had_account boolean DEFAULT false
)
RETURNS json
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public
AS $$
DECLARE
  v_row public.zipzip_players%ROWTYPE;
  v_candidate text;
  v_suffix integer := 0;
  v_final_easy integer;
  v_final_hard integer;
  v_final_coins integer;
  v_delta integer;
  v_was_reset boolean := false;
  v_easy_rank integer := 0;
  v_hard_rank integer := 0;
  v_total_players integer := 0;
BEGIN
  IF p_device_secret IS NULL OR length(trim(p_device_secret)) < 4 THEN
    RETURN json_build_object('error', 'invalid_secret');
  END IF;

  SELECT * INTO v_row
  FROM public.zipzip_players
  WHERE device_secret = p_device_secret
  LIMIT 1;

  IF NOT FOUND THEN
    -- Bu cihazın daha önce sunucuda kaydı vardı ama veritabanından silindi!
    -- Kullanıcıyı yeni rastgele isim, 0 skor ve 0 coin ile tertemiz başlat.
    IF COALESCE(p_had_account, false) THEN
      v_was_reset := true;
      v_final_easy := 0;
      v_final_hard := 0;
      v_final_coins := 0;
    ELSE
      v_final_easy := GREATEST(0, COALESCE(p_easy_score, 0));
      v_final_hard := GREATEST(0, COALESCE(p_hard_score, 0));
      v_final_coins := GREATEST(0, COALESCE(p_local_coins, 0));
    END IF;

    v_candidate := NULLIF(trim(COALESCE(p_default_username, '')), '');
    IF v_candidate IS NULL OR length(v_candidate) < 3 THEN
      v_candidate := 'SkyRunner' || floor(10 + random() * 89)::int;
    END IF;
    v_candidate := left(v_candidate, 16);

    WHILE EXISTS (SELECT 1 FROM public.zipzip_players WHERE lower(username) = lower(v_candidate)) LOOP
      v_suffix := v_suffix + 1;
      v_candidate := left(regexp_replace(v_candidate, '[0-9]+$', ''), 12) || floor(100 + random() * 899)::int;
      EXIT WHEN v_suffix > 20;
    END LOOP;

    INSERT INTO public.zipzip_players (
      device_secret, username, is_guest,
      easy_best_score, hard_best_score,
      character_id, coins, bonus_coins, updated_at
    )
    VALUES (
      p_device_secret, v_candidate, true,
      v_final_easy, v_final_hard,
      COALESCE(NULLIF(trim(p_character_id), ''), 'pink_man'),
      v_final_coins, 0, now()
    )
    RETURNING * INTO v_row;
  ELSE
    v_final_easy := GREATEST(COALESCE(v_row.easy_best_score, 0), GREATEST(0, COALESCE(p_easy_score, 0)));
    v_final_hard := GREATEST(COALESCE(v_row.hard_best_score, 0), GREATEST(0, COALESCE(p_hard_score, 0)));

    -- Delta-güvenli coin birleştirme:
    -- Table Editor'dan doğrudan `coins` sütununu değiştirsen de, `bonus_coins` eklesen de
    -- hem senin verdiğin para hem oyuncunun kazandığı/harcadığı para kaybolmadan eşitlenir!
    IF COALESCE(p_last_synced_coins, -1) < 0 THEN
      v_final_coins := GREATEST(COALESCE(v_row.coins, 0), GREATEST(0, COALESCE(p_local_coins, 0)))
                     + COALESCE(v_row.bonus_coins, 0);
    ELSE
      v_delta := GREATEST(0, COALESCE(p_local_coins, 0)) - p_last_synced_coins;
      v_final_coins := GREATEST(0, COALESCE(v_row.coins, 0) + v_delta + COALESCE(v_row.bonus_coins, 0));
    END IF;

    UPDATE public.zipzip_players
    SET
      easy_best_score = v_final_easy,
      hard_best_score = v_final_hard,
      character_id    = COALESCE(NULLIF(trim(p_character_id), ''), v_row.character_id),
      coins           = v_final_coins,
      bonus_coins     = 0,
      updated_at      = now()
    WHERE device_secret = p_device_secret
    RETURNING * INTO v_row;
  END IF;

  IF COALESCE(v_row.easy_best_score, 0) > 0 THEN
    SELECT COUNT(*) + 1 INTO v_easy_rank
    FROM public.zipzip_players
    WHERE COALESCE(easy_best_score, 0) > v_row.easy_best_score;
  END IF;

  IF COALESCE(v_row.hard_best_score, 0) > 0 THEN
    SELECT COUNT(*) + 1 INTO v_hard_rank
    FROM public.zipzip_players
    WHERE COALESCE(hard_best_score, 0) > v_row.hard_best_score;
  END IF;

  SELECT COUNT(*) INTO v_total_players FROM public.zipzip_players;

  RETURN json_build_object(
    'username', v_row.username,
    'is_guest', v_row.is_guest,
    'best_score', GREATEST(v_row.easy_best_score, v_row.hard_best_score),
    'easy_best_score', v_row.easy_best_score,
    'hard_best_score', v_row.hard_best_score,
    'character_id', v_row.character_id,
    'coins', v_row.coins,
    'was_reset', v_was_reset,
    'rank', CASE WHEN v_hard_rank > 0 THEN v_hard_rank ELSE v_easy_rank END,
    'easy_rank', v_easy_rank,
    'hard_rank', v_hard_rank,
    'total_players', v_total_players
  );
END;
$$;

GRANT EXECUTE ON FUNCTION public.rpc_sync_player_v3(text, text, integer, integer, text, integer, integer, boolean) TO anon, authenticated;

-- ============================================================================
-- HAZIR YÖNETİCİ (ADMIN) KOMUTLARI (İhtiyaç duyduğunda tek satır çalıştır):
-- ============================================================================
-- 1) Bir oyuncunun parasını doğrudan 9999 yap:
--    UPDATE public.zipzip_players SET coins = 9999 WHERE lower(username) = lower('tamergotdaglayan');
--
-- 2) Bir oyuncuya mevcut parasının üstüne +500 hediye coin ekle:
--    UPDATE public.zipzip_players SET bonus_coins = bonus_coins + 500 WHERE lower(username) = lower('tamergotdaglayan');
--
-- 3) İstediğin kullanıcıyı sil (oyunu tekrar açtığında yeni rastgele isim + 0 skor + 0 coin ile başlar):
--    DELETE FROM public.zipzip_players WHERE lower(username) = lower('SILINECEK_KULLANICI');

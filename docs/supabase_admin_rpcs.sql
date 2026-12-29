-- ============================================================================
-- SKYBOUND — Protected Admin Panel RPCs (SECURITY INVOKER + Strict RLS)
-- Callable ONLY by authenticated Supabase Auth user `tamer27celik@gmail.com`.
-- ============================================================================

GRANT SELECT, UPDATE, DELETE ON TABLE public.zipzip_players TO authenticated;

CREATE OR REPLACE FUNCTION public.rpc_admin_add_bonus_coins(
  p_player_id bigint,
  p_amount integer
)
RETURNS json
LANGUAGE plpgsql
SECURITY INVOKER
SET search_path = public
AS $$
DECLARE
  v_row public.zipzip_players%ROWTYPE;
BEGIN
  IF lower(coalesce((select auth.jwt() ->> 'email'), '')) <> 'tamer27celik@gmail.com' THEN
    RAISE EXCEPTION 'Forbidden: admin access required' USING ERRCODE = '42501';
  END IF;

  UPDATE public.zipzip_players
  SET bonus_coins = GREATEST(0, COALESCE(bonus_coins, 0) + COALESCE(p_amount, 0)),
      updated_at = now()
  WHERE id = p_player_id
  RETURNING * INTO v_row;

  IF NOT FOUND THEN
    RETURN json_build_object('success', false, 'error', 'not_found');
  END IF;

  RETURN json_build_object(
    'success', true,
    'id', v_row.id,
    'username', v_row.username,
    'coins', v_row.coins,
    'bonus_coins', v_row.bonus_coins
  );
END;
$$;

CREATE OR REPLACE FUNCTION public.rpc_admin_set_coins(
  p_player_id bigint,
  p_coins integer
)
RETURNS json
LANGUAGE plpgsql
SECURITY INVOKER
SET search_path = public
AS $$
DECLARE
  v_row public.zipzip_players%ROWTYPE;
BEGIN
  IF lower(coalesce((select auth.jwt() ->> 'email'), '')) <> 'tamer27celik@gmail.com' THEN
    RAISE EXCEPTION 'Forbidden: admin access required' USING ERRCODE = '42501';
  END IF;

  UPDATE public.zipzip_players
  SET coins = GREATEST(0, COALESCE(p_coins, 0)),
      bonus_coins = 0,
      updated_at = now()
  WHERE id = p_player_id
  RETURNING * INTO v_row;

  IF NOT FOUND THEN
    RETURN json_build_object('success', false, 'error', 'not_found');
  END IF;

  RETURN json_build_object(
    'success', true,
    'id', v_row.id,
    'username', v_row.username,
    'coins', v_row.coins,
    'bonus_coins', v_row.bonus_coins
  );
END;
$$;

CREATE OR REPLACE FUNCTION public.rpc_admin_delete_player(
  p_player_id bigint
)
RETURNS json
LANGUAGE plpgsql
SECURITY INVOKER
SET search_path = public
AS $$
DECLARE
  v_deleted_username text;
BEGIN
  IF lower(coalesce((select auth.jwt() ->> 'email'), '')) <> 'tamer27celik@gmail.com' THEN
    RAISE EXCEPTION 'Forbidden: admin access required' USING ERRCODE = '42501';
  END IF;

  DELETE FROM public.zipzip_players
  WHERE id = p_player_id
  RETURNING username INTO v_deleted_username;

  IF NOT FOUND THEN
    RETURN json_build_object('success', false, 'error', 'not_found');
  END IF;

  RETURN json_build_object('success', true, 'deleted_username', v_deleted_username);
END;
$$;

REVOKE ALL ON FUNCTION public.rpc_admin_add_bonus_coins(bigint, integer) FROM PUBLIC, anon;
REVOKE ALL ON FUNCTION public.rpc_admin_set_coins(bigint, integer) FROM PUBLIC, anon;
REVOKE ALL ON FUNCTION public.rpc_admin_delete_player(bigint) FROM PUBLIC, anon;

GRANT EXECUTE ON FUNCTION public.rpc_admin_add_bonus_coins(bigint, integer) TO authenticated;
GRANT EXECUTE ON FUNCTION public.rpc_admin_set_coins(bigint, integer) TO authenticated;
GRANT EXECUTE ON FUNCTION public.rpc_admin_delete_player(bigint) TO authenticated;

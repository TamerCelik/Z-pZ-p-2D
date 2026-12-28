-- ============================================================================
-- SKYBOUND — Supabase Security & Performance Hardening (RLS + search_path + Indexes)
-- ============================================================================

-- 1) Lock search_path = public on all existing SECURITY DEFINER RPC functions
--    (eliminates all 9 `function_search_path_mutable` security advisories)
ALTER FUNCTION public.rpc_change_username(text, text) SET search_path = public;
ALTER FUNCTION public.rpc_get_leaderboard(text, integer) SET search_path = public;
ALTER FUNCTION public.rpc_get_leaderboard_v2(text, integer) SET search_path = public;
ALTER FUNCTION public.rpc_mp_create_room(text, text, text, boolean) SET search_path = public;
ALTER FUNCTION public.rpc_mp_join_room(text, text, text, text) SET search_path = public;
ALTER FUNCTION public.rpc_mp_leave_room(text, text) SET search_path = public;
ALTER FUNCTION public.rpc_mp_sync_state(text, text, real, real, real, integer, integer, boolean, boolean, boolean, boolean) SET search_path = public;
ALTER FUNCTION public.rpc_sync_player(text, text, integer, text) SET search_path = public;
ALTER FUNCTION public.rpc_sync_player_v2(text, text, integer, integer, text) SET search_path = public;
ALTER FUNCTION public.rpc_sync_player_v3(text, text, integer, integer, text, integer, integer, boolean) SET search_path = public;

-- 2) Ensure RLS is strictly enabled on all public tables and revoke direct anon table writes
ALTER TABLE public.zipzip_players ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.multiplayer_rooms ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.leaderboard_players ENABLE ROW LEVEL SECURITY;

REVOKE INSERT, UPDATE, DELETE ON TABLE public.zipzip_players FROM anon;
REVOKE INSERT, UPDATE, DELETE ON TABLE public.multiplayer_rooms FROM anon;
REVOKE INSERT, UPDATE, DELETE ON TABLE public.leaderboard_players FROM anon;

-- 3) Explicit Admin-Only RLS Policies (TO authenticated + exact verified admin email)
--    Non-admin / anonymous direct table queries are denied; game clients only use scoped RPCs.
DROP POLICY IF EXISTS "admin_full_access_zipzip_players" ON public.zipzip_players;
CREATE POLICY "admin_full_access_zipzip_players"
  ON public.zipzip_players
  FOR ALL
  TO authenticated
  USING (lower(coalesce((select auth.jwt() ->> 'email'), '')) = 'tamer27celik@gmail.com')
  WITH CHECK (lower(coalesce((select auth.jwt() ->> 'email'), '')) = 'tamer27celik@gmail.com');

DROP POLICY IF EXISTS "admin_full_access_multiplayer_rooms" ON public.multiplayer_rooms;
CREATE POLICY "admin_full_access_multiplayer_rooms"
  ON public.multiplayer_rooms
  FOR ALL
  TO authenticated
  USING (lower(coalesce((select auth.jwt() ->> 'email'), '')) = 'tamer27celik@gmail.com')
  WITH CHECK (lower(coalesce((select auth.jwt() ->> 'email'), '')) = 'tamer27celik@gmail.com');

DROP POLICY IF EXISTS "admin_full_access_leaderboard_players" ON public.leaderboard_players;
CREATE POLICY "admin_full_access_leaderboard_players"
  ON public.leaderboard_players
  FOR ALL
  TO authenticated
  USING (lower(coalesce((select auth.jwt() ->> 'email'), '')) = 'tamer27celik@gmail.com')
  WITH CHECK (lower(coalesce((select auth.jwt() ->> 'email'), '')) = 'tamer27celik@gmail.com');

-- 4) Performance indexes for Easy & Hard leaderboards on zipzip_players
CREATE INDEX IF NOT EXISTS idx_zipzip_players_easy_score
  ON public.zipzip_players (easy_best_score DESC, updated_at ASC);

CREATE INDEX IF NOT EXISTS idx_zipzip_players_hard_score
  ON public.zipzip_players (hard_best_score DESC, updated_at ASC);

-- Read-only verification for the Supabase SQL Editor. No data rows are read.
with expected_tables(table_name) as (
    values
        ('profiles'::text),
        ('novels'),
        ('chapters'),
        ('reading_progress'),
        ('bookmarks')
),
expected_commands(command_name) as (
    values
        ('select'::text),
        ('insert'),
        ('update'),
        ('delete')
),
expected_policies as (
    select
        tables.table_name,
        tables.table_name || '_' || commands.command_name || '_own' as policy_name
    from expected_tables tables
    cross join expected_commands commands
),
actual_tables as (
    select
        relation.relname::text as table_name,
        relation.relrowsecurity as row_security_enabled
    from pg_class relation
    join pg_namespace ns on ns.oid = relation.relnamespace
    where ns.nspname = 'public'
      and relation.relkind in ('r', 'p')
)
select
    expected.table_name,
    actual.table_name is not null as table_exists,
    coalesce(actual.row_security_enabled, false) as row_security_enabled,
    case
        when expected.table_name <> 'profiles' then true
        else (
            select count(*) = 5
            from information_schema.columns columns
            where columns.table_schema = 'public'
              and columns.table_name = 'profiles'
              and columns.column_name in ('id', 'display_name', 'email', 'created_at', 'last_sign_in_at')
        )
    end as required_profile_columns_exist,
    coalesce(policy_list.policies, '[]'::jsonb) as attached_policies,
    coalesce(missing_list.policy_names, '{}'::text[]) as missing_expected_policies,
    coalesce(unexpected_list.policy_names, '{}'::text[]) as unexpected_policies,
    case
        when actual.table_name is null then 'MISSING_TABLE'
        when not actual.row_security_enabled then 'RLS_DISABLED'
        when expected.table_name = 'profiles'
             and not (
                 select count(*) = 5
                 from information_schema.columns columns
                 where columns.table_schema = 'public'
                   and columns.table_name = 'profiles'
                   and columns.column_name in ('id', 'display_name', 'email', 'created_at', 'last_sign_in_at')
             ) then 'PROFILE_COLUMNS_MISSING'
        when cardinality(coalesce(missing_list.policy_names, '{}'::text[])) > 0 then 'MISSING_POLICY'
        when cardinality(coalesce(unexpected_list.policy_names, '{}'::text[])) > 0 then 'UNEXPECTED_POLICY'
        else 'OK'
    end as status
from expected_tables expected
left join actual_tables actual
    on actual.table_name = expected.table_name
left join lateral (
    select jsonb_agg(
        jsonb_build_object(
            'name', p.policyname,
            'command', p.cmd,
            'roles', p.roles,
            'using', p.qual,
            'with_check', p.with_check
        )
        order by p.policyname
    ) as policies
    from pg_policies p
    where p.schemaname = 'public'
      and p.tablename = expected.table_name
) policy_list on true
left join lateral (
    select array_agg(expected_policy.policy_name order by expected_policy.policy_name) as policy_names
    from expected_policies expected_policy
    where expected_policy.table_name = expected.table_name
      and not exists (
          select 1
          from pg_policies p
          where p.schemaname = 'public'
            and p.tablename = expected_policy.table_name
            and p.policyname = expected_policy.policy_name
      )
) missing_list on true
left join lateral (
    select array_agg(p.policyname order by p.policyname) as policy_names
    from pg_policies p
    where p.schemaname = 'public'
      and p.tablename = expected.table_name
      and not exists (
          select 1
          from expected_policies expected_policy
          where expected_policy.table_name = expected.table_name
            and expected_policy.policy_name = p.policyname
      )
) unexpected_list on true
order by expected.table_name;

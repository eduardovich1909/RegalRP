import { format } from 'api/formatter';

// Currency values are supplied by the existing realtor RPC; only presentation changes.
export const realtyMoney = value => '$ ' + String(format('money', value) ?? '').replace(/\./g, ' ');

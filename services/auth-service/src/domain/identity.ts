export interface Identity {
  id: string;
  phone: string;
  password: string;
  username: string;
  role: 'customer' | 'admin';
  email: string | null;
}

export function registration(input: Record<string, unknown>) {
  const phone = typeof input.phone === 'string' ? input.phone.trim() : '';
  const password = typeof input.password === 'string' ? input.password : '';
  if (!/^\+?[0-9]{9,15}$/.test(phone)) throw new Error('Phone must contain 9-15 digits');
  if (password.length < 8 || Buffer.byteLength(password, 'utf8') > 72)
    throw new Error('Password must be 8 characters or more and at most 72 UTF-8 bytes');
  const username = typeof input.username === 'string' ? input.username.trim() : 'Khách lẻ';
  if (username.length > 200) throw new Error('Username too long');
  const email = typeof input.email === 'string' ? input.email : null;
  if (email && (email.length > 200 || !/^.+@.+\..+$/.test(email))) throw new Error('Invalid email');
  return { phone, password, username, email, role: 'customer' as const };
}

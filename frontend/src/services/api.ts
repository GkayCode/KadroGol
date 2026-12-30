import axios from 'axios';

export const api = axios.create({ baseURL: import.meta.env.VITE_API_URL ?? 'http://localhost:5000/api', timeout: 15000 });
export const storedToken = () => sessionStorage.getItem("kadrogol.token") ?? localStorage.getItem("kadrogol.token");
api.interceptors.request.use((config) => {
  const token = storedToken();
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});
api.interceptors.response.use((response) => response, (error: unknown) => {
  if (axios.isAxiosError(error) && error.response?.status === 401 && error.config?.headers.Authorization === `Bearer ${storedToken()}`) window.dispatchEvent(new Event('kadrogol:unauthorized'));
  return Promise.reject(error);
});

export type Role = 'Player' | 'Manager' | 'Admin';
export interface SessionUser { id: number; firstName: string; lastName: string; email: string; role: Role }
export interface MatchSummary { perPlayerFee: number; id: number; matchDateTime: string; durationMinutes: number; totalPrice: number; maxPlayers: number; currentPlayers: number; pitch: string | null; city: string; district: string; requestedPosition: string }
export interface PitchSummary { imageUrl?: string; isRejected?: boolean; id: number; name: string; city: string; district: string; address: string; pricePerHour: number; hasParking: boolean; hasShower: boolean; isActive: boolean }
export interface ProvinceOption { id: number; name: string }
export interface DistrictOption { id: number; provinceId: number; name: string }
export interface SocialPost {
  id: number; matchId: number; description: string; ownerId: number; owner: string; avatarUrl: string | null;
  city: string; district: string; pitch: string | null; matchDateTime: string; missingPlayers: number;
  perPlayerFee: number; requestedPosition: string; status: string; likes: number; interested: number;
  likedByMe: boolean; markedInterestedByMe: boolean; sharedMatches: number;
  goalkeeperStar: number; defenderStar: number; midfielderStar: number; forwardStar: number;
  contactPreference: 'InAppOnly' | 'ShareEmailWithApprovedPlayers';
}
export interface NewPlayer {
  id: number; firstName: string; lastName: string; createdAt: string; avatarUrl: string | null; bio: string | null;
  city: string | null; district: string | null; goalkeeperStar: number; defenderStar: number; midfielderStar: number; forwardStar: number;
}
export const dataService = {
  async provinces() { return (await api.get<ProvinceOption[]>('/locations/provinces')).data; },
  async districts(provinceId: number) { return (await api.get<DistrictOption[]>(`/locations/provinces/${provinceId}/districts`)).data; },
  async socialFeed(params: { city?: string; district?: string; allTurkey?: boolean; from?: string; to?: string; position?: string } = {}) { return (await api.get<SocialPost[]>('/social/feed', { params })).data; },
  async newPlayers(params: { city?: string; district?: string; allTurkey?: boolean } = {}) { return (await api.get<NewPlayer[]>('/social/new-players', { params })).data; },
  async createSocialPost(input: { description: string; city: string; district: string; pitchId: number | null; matchDateTime: string; missingPlayers: number; positions: string; perPlayerFee: number; contactPreference: 'InAppOnly' | 'ShareEmailWithApprovedPlayers' }) { return api.post('/social/posts', input); },
  async setSocialInterest(postId: number, type: 'Like' | 'Interested') { return (await api.put<{ active: boolean }>(`/social/posts/${postId}/interests/${type}`)).data; },
  async socialPlayers(search: string) { return (await api.get<Array<{ id: number; firstName: string; lastName: string; avatarUrl: string | null; sharedMatches: number }>>('/social/players', { params: { search } })).data; },
  async socialInvitations() { return (await api.get<Array<{ id: number; matchId: number; inviterId: number; inviteeId: number; status: string; createdAt: string; city: string; district: string; matchDateTime: string; inviter: string }>>('/social/invitations')).data; },
  async invitePlayer(matchId: number, playerId: number) { return api.post(`/social/matches/${matchId}/invitations`, { playerId }); },
  async decideInvitation(id: number, accept: boolean) { return api.post(`/social/invitations/${id}/decision`, { accept }); },
  async shareEmail(postId: number) { return (await api.get<{ email: string }>(`/social/posts/${postId}/contact`)).data; },
  async upcoming() {
    return (await api.get<Array<{ matchId: number; matchDateTime: string; pitch: string | null }>>('/me/upcoming')).data;
  },
  async pitches() { return (await api.get<PitchSummary[]>('/pitches')).data; },
  async createMatch(input: { missingPlayers: number; pitchId: number; matchDateTime: string; durationMinutes: number; totalPrice: number; maxPlayers: number; requestedPosition: string }) { return (await api.post('/matches', input)).data; },
  async requests() { return (await api.get<Array<{ id: number; requestedPosition: string; status: string; matchId: number; matchDateTime: string; pitch: string | null }>>('/me/requests')).data; },
  async ownMatches() { return (await api.get<Array<{ id: number; matchDateTime: string; durationMinutes: number; maxPlayers: number; currentPlayers: number; status: string; pitch: string | null }>>('/me/matches')).data; },
  async updateMatchStatus(matchId: number, status: 'Completed' | 'Cancelled', score?: {homeScore:number;awayScore:number}) { return (await api.post<{ status: string }>(`/matches/${matchId}/status`, { status, ...score })).data; },
  async incoming(matchId: number) { return (await api.get<Array<{ id: number; requestedPosition: string; message: string | null; status: string; user: string }>>(`/matches/${matchId}/requests`)).data; },
  async decide(matchId: number, requestId: number, approve: boolean) { return api.post(`/matches/${matchId}/requests/${requestId}/decision`, { approve }); },
  async join(matchId: number, requestedPosition: string, message: string) { return api.post(`/matches/${matchId}/requests`, { requestedPosition, message }); },
  async profile(input: { avatarUrl: string | null; bio: string; goalkeeperStar: number; defenderStar: number; midfielderStar: number; forwardStar: number; allowEmailSharing: boolean; showInCommunity: boolean; city: string | null; district: string | null }) { return (await api.put('/me/profile', input)).data; },
  async me() { return (await api.get('/me')).data as SessionUser & { profile: { avatarUrl: string | null; bio: string | null; allowEmailSharing: boolean; showInCommunity: boolean; goalkeeperStar: number; defenderStar: number; midfielderStar: number; forwardStar: number; city: string | null; district: string | null } | null }; },
  async history() { return (await api.get<{ matches: Array<{ homeScore:number|null; awayScore:number|null; status:string; matchId: number; matchDateTime: string; pitch: string | null }>; teammates: Array<{ avatarUrl?:string; userId: number; name: string; matchesTogether: number }> }>('/me/history')).data; },
  async managerPitches() { return (await api.get<PitchSummary[]>('/manager/pitches')).data; },
  async createPitch(input: Omit<PitchSummary, 'id' | 'isActive'>) { return api.post<PitchSummary>('/pitches', input); },
  async updatePitch(id: number, input: Omit<PitchSummary, 'id' | 'isActive'>) { return (await api.put<PitchSummary>(`/pitches/${id}`, input)).data; },
  async managerMatches(pitchId: number) { return (await api.get<Array<{ id: number; matchDateTime: string; durationMinutes: number; totalPrice: number; currentPlayers: number; maxPlayers: number; status: string; creatorEmail:string; start:string; end:string; title:string; creator: string; pitch: string | null }>>(`/manager/pitches/${pitchId}/matches`)).data; },
  async report(from: string, to: string) { return (await api.get<{ matchCount: number; expectedRevenue: number }>('/manager/reports', { params: { from, to } })).data; },
  async adminStats() { return (await api.get<Record<string, number>>('/admin/stats')).data; },
  async users(search: string) { return (await api.get<Array<{ id: number; firstName: string; lastName: string; email: string; role: string; isActive: boolean }>>('/admin/users', { params: { search } })).data; },
  async setUserActive(id: number, isActive: boolean) { return api.put(`/admin/users/${id}/active`, { isActive }); },
  async pendingPitches() { return (await api.get<Array<{ id: number; name: string; city: string; district: string; manager: string; pricePerHour: number }>>('/admin/pitches/pending')).data; },
  async approvePitch(id: number) { return api.post(`/admin/pitches/${id}/approve`); },
  async audit() { return (await api.get<Array<{ id: number; actorId: number | null; action: string; entityType: string; entityId: string; createdAt: string }>>('/admin/audit')).data; },
};
export const authService = {
  async changePassword(currentPassword: string, newPassword: string) {
    await api.put('/admin/me/password', { currentPassword, newPassword });
  },
  async login(email: string, password: string) { return (await api.post<{ accessToken: string; expiresAt: string; user: SessionUser }>('/auth/login', { email, password })).data; },
  async registrationOptions() { return (await api.get<{ requireVerification: boolean }>('/auth/registration-options')).data; },
  async sendCode(email: string) { await api.post('/auth/verification-code', { email }); },
  async register(data: { verificationCode?: string; firstName: string; lastName: string; email: string; password: string; role: 'Player' | 'Manager'; city?: string; district?: string }) { return (await api.post('/auth/register', data)).data; },
};
export const matchService = {
  async search(params: { city?: string; district?: string; allTurkey?: boolean; date?: string; position?: string } = {}) { return (await api.get<MatchSummary[]>('/matches', { params })).data; },
  async detail(id: number) { return (await api.get(`/matches/${id}`)).data; },
};

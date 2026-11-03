export type Message = {
  id: string
  senderId: string
  senderDisplayName: string
  senderImageUrl: string
  recipientId: string
  recipientDisplayName: string
  recipientImageUrl: string
  content: string
  dateRead?: string // Optional, as the message may not have been read yet
  messageSent: string
  currentUserSender?: boolean
}
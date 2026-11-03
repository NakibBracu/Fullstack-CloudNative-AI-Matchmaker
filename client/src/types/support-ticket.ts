// Maps to CreateTicketDto
export type SubmitTicketRequest = {
  name: string;
  email: string;
  subject: string;
  message: string;
  recaptchaToken: string;
}

// Maps to AdminReplyDto
export type AdminReplyRequest = {
  replyMessage: string;
}

// Maps to the anonymous object returned by GetOpenTickets()
export type AdminOpenTicket = {
  id: string;
  ticketNumber: string;
  name: string;
  email: string;
  subject: string;
  message: string;
  createdAt: string;
}

// Maps to the anonymous object returned by GetTicketStatus()
export type TicketStatusResponse = {
  ticketNumber: string;
  status: number; // 0 = Open, 1 = Replied, 2 = Closed
  subject: string;
  message: string;
  adminReply: string | null;
  createdAt: string;
  repliedAt: string | null;
};
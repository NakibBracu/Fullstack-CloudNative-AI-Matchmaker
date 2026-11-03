import { inject, Injectable, signal } from '@angular/core';
import { environment } from '../../environments/environment';
import { HttpClient, HttpParams } from '@angular/common/http';
import { PaginatedResult } from '../../types/pagination';
import { Message } from '../../types/message';
import { AccountService } from './account-service';
import {
  HubConnection
} from '@microsoft/signalr/dist/esm/HubConnection';
import {
  HubConnectionBuilder
} from '@microsoft/signalr/dist/esm/HubConnectionBuilder';

@Injectable({
  providedIn: 'root'
})
export class MessageService {

  private baseUrl = environment.apiUrl;
  private hubUrl = environment.hubUrl;

  private http = inject(HttpClient);
  private accountService = inject(AccountService);

  private hubConnection?: HubConnection;

  messageThread = signal<Message[]>([]);

  createHubConnection(otherUserId: string) {

    const currentUser =
      this.accountService.currentUser();

    if (!currentUser) return;

    this.hubConnection =
      new HubConnectionBuilder()
        .withUrl(
          this.hubUrl +
            'message?userId=' +
            otherUserId,
          {    
            withCredentials: true // Automatically sends the HttpOnly cookie
          }
        )
        .withAutomaticReconnect()
        .build();

    this.hubConnection
      .start()
      .catch(error =>
        console.log(error)
      );

    this.hubConnection.on(
      'ReceiveMessageThread',
      (messages: Message[]) => {

        this.messageThread.set(
          messages.map(message => ({
            ...message,

            currentUserSender:
              message.senderId !== otherUserId
          }))
        );
      }
    );

    this.hubConnection.on(
      'NewMessage',
      (message: Message) => {

        message.currentUserSender =
          message.senderId === currentUser.id;

        this.messageThread.update(
          messages => [
            ...messages,
            message
          ]
        );
      }
    );
  }

  stopHubConnection() {

    this.hubConnection
      ?.stop()
      .catch(error =>
        console.log(error)
      );
  }

  getMessages(
    container: string,
    pageNumber: number,
    pageSize: number
  ) {

    let params = new HttpParams();

    params = params.append(
      'pageNumber',
      pageNumber
    );

    params = params.append(
      'pageSize',
      pageSize
    );

    params = params.append(
      'container',
      container
    );

    return this.http.get<
      PaginatedResult<Message>
    >(
      this.baseUrl + 'messages',
      { params }
    );
  }

  getMessageThread(memberId: string) {

    return this.http.get<Message[]>(
      this.baseUrl +
      'messages/thread/' +
      memberId
    );
  }

  sendMessage(
    recipientId: string,
    content: string
  ) {

    return this.hubConnection?.invoke(
      'SendMessage',
      {
        recipientId,
        content
      }
    );
  }


  // =====================================================
  // VIDEO CALL SIGNALR METHODS
  // =====================================================

  sendVideoCallInvitation(
    recipientId: string,
    callId: string,
    roomName: string
  ) {

    return this.hubConnection?.invoke(
      'SendVideoCallInvitation',
      recipientId,
      callId,
      roomName
    );
  }


  acceptVideoCall(
    callerId: string,
    callId: string
  ) {

    return this.hubConnection?.invoke(
      'AcceptVideoCall',
      callerId,
      callId
    );
  }


  rejectVideoCall(
    callerId: string,
    callId: string
  ) {

    return this.hubConnection?.invoke(
      'RejectVideoCall',
      callerId,
      callId
    );
  }


  endVideoCall(
    otherUserId: string,
    callId: string
  ) {

    return this.hubConnection?.invoke(
      'EndVideoCall',
      otherUserId,
      callId
    );
  }


  deleteMessage(id: string) {

    return this.http.delete(
      this.baseUrl + 'messages/' + id
    );
  }
}
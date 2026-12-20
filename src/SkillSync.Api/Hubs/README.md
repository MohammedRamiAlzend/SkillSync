# Hubs

SignalR `NotificationHub` at `/hubs/notifications`: JWT-authenticated
(access_token query parameter for the socket), one group per user, pushes
`notification` events. `SignalRRealtimeNotifier` implements the Application
`IRealtimeNotifier` port.

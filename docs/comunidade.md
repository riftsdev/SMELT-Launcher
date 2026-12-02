# Comunidade e autorização

O site oficial usa cookies da sessão web nas chamadas abaixo. O launcher atual recebe um token de dispositivo pelo fluxo `POST /api/launcher/start` e o envia apenas às rotas de biblioteca e desconexão do launcher. A autorização e a autenticação multifator continuam no navegador. O cliente não captura cookies, senhas ou conteúdo de chat.

| Ação disponível hoje | Integração do site verificada no cliente web |
| --- | --- |
| Amigos, convites e notificações | `GET /api/member/social/summary`, `GET search?username=…`, `POST friend` |
| Conversas entre amigos | `GET messages?peer=…`, `POST message`, `POST read` |
| Perfil público | `/perfil/{username}` no navegador, sujeito à visibilidade definida na conta |
| Privacidade do perfil e atividade recente | `GET privacy` e `POST privacy` |
| Bloqueios e denúncias | `POST block`, `POST report` |

Os nomes relativos da tabela usam o prefixo `/api/member/social/`. O botão Comunidade abre `/conta`. As abas Amigos, Notificações e Perfil do site controlam as respectivas operações. O site não expõe uma rota direta verificada para cada aba. Nenhum serviço social fica consultando dados em segundo plano no launcher.

## Contrato proposto para um cliente nativo

As rotas abaixo são propostas para revisão do servidor. O servidor precisará oferecer consentimento no navegador, escopos distintos de leitura e escrita, expiração e revogação. Tokens antigos continuam com as permissões originais. O cliente deverá mostrar o recurso nativo somente quando o servidor anunciar a capacidade e o usuário autorizá-la.

Prefixo sugerido: `/api/launcher/social`. Enviar `Authorization: Bearer <device-token>` por HTTPS apenas à origem oficial. Datas em UTC e IDs opacos.

| Operação | Escopo | Requisição | Resposta esperada |
| --- | --- | --- | --- |
| Amigos, convites e bloqueados | `friends:read` | `GET /friends?cursor=…` | `{items:[{peer_id,display_name,relationship}],next_cursor}` |
| Gerenciar amizade | `friends:write` | `POST /friends/actions {peer_id,action,request_id}` | Relação atual após request/accept/decline/remove |
| Ler conversa | `chat:read` | `GET /messages?peer_id=…&before=…` | Página ordenada de mensagens autorizadas e cursor |
| Enviar mensagem | `chat:write` | `POST /messages {peer_id,body,client_message_id}` | ID e horário do servidor, com deduplicação por remetente |
| Notificações | `notifications:read` | `GET /notifications?cursor=…` | Itens visíveis, contagem de não lidas e cursor |
| Confirmar leitura | `notifications:write` | `POST /notifications/read {ids:[]}` | Contagem restante |
| Perfil e atividade | `profile:read` | `GET /profiles/{username}` | Campos visíveis ao solicitante, atividade opcional de amigos |
| Registrar atividade do launcher | `presence:write` | `PUT /presence {game_id,state}` | Prazo de validade, somente após consentimento explícito |
| Bloquear ou desbloquear | `safety:write` | `PUT /blocks/{peer_id} {enabled}` | Estado aplicado pelo servidor |
| Denunciar | `reports:write` | `POST /reports {peer_id,message_id?,reason,request_id}` | Protocolo opaco e confirmação de recebimento |

O servidor determina o remetente pelo token e reavalia amizade, bloqueios e visibilidade a cada requisição. Uma mensagem citada em denúncia deve estar visível ao denunciante. Presença deve expirar com o encerramento ou inatividade do cliente e respeitar a preferência de privacidade do titular. Evitar registrar corpos de mensagem, credenciais ou motivos de denúncia em telemetria.

Respostas de erro propostas: 401 para dispositivo expirado/revogado, 403 para escopo insuficiente, 404 uniforme para recurso privado ou inexistente, 409 para mudança de relação concorrente e 429 com `Retry-After` para limite de uso. Resultados paginados e consultas somente com a tela aberta evitam tráfego ocioso.

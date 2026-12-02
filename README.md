# SMELT Launcher • Alpha 0.2

Cliente nativo em C# para Windows 10 e 11. A branch evolui o código, o ícone e o instalador do ZIP Alpha 0.1 incluído no repositório. O identificador do instalador e o formato dos dados anteriores continuam compatíveis.

## Experimentar o cliente

1. Em **Actions → SMELT Launcher - Windows Setup**, abra uma execução aprovada para a revisão desejada e baixe **SMELT-Setup-Windows**.
2. Extraia o ZIP. Compare a saída de `Get-FileHash .\SMELT-Setup.exe -Algorithm SHA256` com `SHA256.txt`. O instalador desta alpha é distribuído sem assinatura Authenticode.
3. Execute `SMELT-Setup.exe`. A instalação é por usuário. Em **Conectar conta**, confira o código no navegador oficial, autorize o dispositivo e volte ao launcher para **Sincronizar**.

## Usar

- **Loja, Biblioteca e Favoritos** exibem o catálogo público ou a coleção autorizada. Busque por nome ou gênero. Selecione um cartão com o mouse ou as setas. **Opções → Detalhes** mostra descrição e informações do arquivo local.
- **Baixar para Windows** usa a rota oficial da SMELT. O cliente informa bytes, velocidade e, quando o tamanho é conhecido, o tempo restante. Após cancelar, escolha o mesmo jogo e baixe novamente. A retomada depende da versão, de uma resposta parcial válida e de um ETag forte, data de modificação confiável ou SHA-256 oficial. Se o servidor não confirmar a continuidade, a transferência recomeça. O limite por arquivo é 2 GiB.
- **Downloads → Instalar** apresenta o caminho, a disponibilidade de hash oficial e um pedido de autorização. ZIPs e EXEs portáteis usam uma pasta gerenciada. Para EXE/MSI com instalador próprio, conclua o assistente do desenvolvedor e escolha o executável do jogo. **Opções → Vincular executável já instalado** permite concluir essa etapa depois.
- **Instalados → Jogar** inicia o executável escolhido. **Desinstalar** pede confirmação para excluir a pasta gerenciada, inclusive dados que o jogo tenha salvo nela. Jogos com instalador próprio usam **Aplicativos** do Windows. Após removê-los, a mesma ação limpa o vínculo. Excluir um download é uma operação separada.
- Uma mudança na versão publicada aparece nos cartões de downloads e instalados. O launcher não aplica atualizações automáticas. A versão do catálogo é um identificador do editor e pode ser uma tag como `serra-alta-hud-3`.
- **Comunidade** abre a conta no navegador. Amigos, mensagens, notificações, privacidade, bloqueios e denúncias permanecem sob a sessão do site. Em **Minha conta**, um perfil vinculado oferece o atalho para seu perfil público.
- **Modo econômico** conserva a arte do destaque, desativa a transição e dispensa imagens nos cartões. A escolha persiste entre sessões.

## Compilar e testar no Windows

Requisitos de desenvolvimento: .NET Framework 4.8 com o compilador de Framework e Inno Setup 6 com o idioma Português Brasileiro. No Prompt de Comando, a partir da raiz:

```bat
src\GERAR-EXE.cmd --ci
tests\run.cmd
src\GERAR-INSTALADOR.cmd --ci
```

O instalador sai em `src\release\SMELT-Setup.exe`. O workflow executa o build, os testes e a instalação/abertura/desinstalação em Windows Server 2025. Em **Run workflow**, a opção de teste público adicional consulta a loja, renderiza a capa e transfere um pacote Windows real para uma pasta temporária. Quando o editor publica um digest, o teste confere os bytes recebidos. Essa verificação não instala o jogo transferido.

## Desenvolvimento

| Diretório | Conteúdo |
| --- | --- |
| `src/` | Modelos do Alpha 0.1, aplicação WinForms, catálogo, autenticação, interface, armazenamento, transferências e instalador |
| `tests/` | Testes em Windows com transporte HTTP controlado e verificação pública opcional |
| `.github/workflows/` | CI de revisão, build e artefatos |
| `docs/` | Decisões da Alpha 0.2, contratos da comunidade e documentação histórica |

[Alterações e validação](docs/alpha-0.2.md) · [Contratos da comunidade](docs/comunidade.md) · [Servidor oficial](https://smelt.kg-digital-studio.workers.dev/)

# SMELT Launcher — Alpha 0.1

Cliente Windows da [SMELT](https://smelt.kg-digital-studio.workers.dev/).

## Compilar o instalador
Envie `SMELT-Launcher-Setup-Alpha.zip` (pacote de código-fonte) para a raiz deste repositório, sem extrair. O GitHub Actions extrairá o pacote e executará o build do Windows. Também é possível iniciar o workflow manualmente em Actions.

Após um build bem-sucedido, baixe o artefato **SMELT-Setup-Windows**, extraia `SMELT-Setup.exe` e teste antes de publicar na loja. O executável não é assinado digitalmente. Confira o SHA-256 fornecido e não desative proteções do Windows.

O código-fonte e os scripts do pacote são compilados no runner; nenhum segredo da loja é necessário.

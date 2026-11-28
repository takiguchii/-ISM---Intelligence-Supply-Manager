# Planilhas e importação de arquivos

## O que faz

Permite carregar arquivos de produtos, fornecedores e documentos de recebimento para o ISM. A importação apresenta uma prévia antes de gravar os dados, para o usuário revisar o que será incluído ou atualizado.

## Como usar

1. Em **Integrações**, deixe **Planilhas** ativada.
2. Abra a aba **Importar dados** e selecione o arquivo aceito pelo fluxo (planilha, imagem ou PDF, conforme o tipo de importação).
3. Revise os dados apresentados na etapa de confirmação.
4. Confirme para gravar. Consulte o resultado na aba **Histórico**.

## Fluxo

```text
Arquivo -> API valida tipo e integração ativa -> análise e prévia
                                                 |
                                      usuário revisa os dados
                                                 |
                                                 v
                                  confirmação -> persistência no ISM
                                                 |
                                                 v
                                      histórico e resultado
```

O backend verifica a ativação nos endpoints de prévia, confirmação e importação; esconder ou desabilitar a tela não é a única barreira. Se Planilhas for desligada durante uma revisão, a prévia atual é descartada no frontend e uma confirmação enviada diretamente também é bloqueada pela API. O histórico continua disponível para consulta.

## Limites atuais

Os formatos e campos dependem do fluxo selecionado. Imagens e PDFs usam o serviço de leitura configurado para o ambiente. O botão de ativação apenas libera a importação; não agenda processamento automático de arquivos.

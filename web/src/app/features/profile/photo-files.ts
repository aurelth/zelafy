import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import { Crop, Size } from '../../shared/util/zoom-view';

/** Uma foto escolhida e já aberta pelo navegador, pronta para o recorte. */
export interface OpenedPhoto {
  /** O endereço local da foto: quem abriu a solta com `close`. */
  readonly url: string;
  readonly image: CanvasImageSource;
  readonly size: Size;
}

/** O lado da foto que vai para o servidor: sobra para o maior círculo do site, mesmo em tela de alta densidade. */
const SIDE = 512;
const QUALITY = 0.9;

/** Abrir e recortar a foto no próprio navegador: a única parte que mexe com imagem e com canvas. */
@Injectable({ providedIn: 'root' })
export class PhotoFiles {
  private readonly doc = inject(DOCUMENT);

  /** Abre a foto escolhida. Falha se o navegador não a entende (um arquivo que só tem nome de foto). */
  async open(file: File): Promise<OpenedPhoto> {
    const url = URL.createObjectURL(file);
    const image = new Image();
    image.src = url;
    try {
      await image.decode();
      return { url, image, size: { width: image.naturalWidth, height: image.naturalHeight } };
    } catch (error: unknown) {
      URL.revokeObjectURL(url);
      throw error;
    }
  }

  close(photo: OpenedPhoto): void {
    URL.revokeObjectURL(photo.url);
  }

  /**
   * O quadrado escolhido, como JPG de 512 pontos. É desenhado de novo, ponto a ponto: o que a câmera escreve dentro do
   * arquivo (o lugar, o aparelho) não sai daqui. O fundo branco é para a parte transparente de um PNG.
   */
  async crop(photo: OpenedPhoto, { x, y, side }: Crop): Promise<Blob> {
    const canvas = this.doc.createElement('canvas');
    canvas.width = SIDE;
    canvas.height = SIDE;
    const paper = canvas.getContext('2d');
    if (paper === null) {
      throw new Error('Sem canvas neste navegador.');
    }
    paper.fillStyle = '#ffffff';
    paper.fillRect(0, 0, SIDE, SIDE);
    paper.imageSmoothingQuality = 'high';
    paper.drawImage(photo.image, x, y, side, side, 0, 0, SIDE, SIDE);
    const blob = await new Promise<Blob | null>((resolve) => {
      canvas.toBlob(resolve, 'image/jpeg', QUALITY);
    });
    if (blob === null) {
      throw new Error('O navegador não gerou a foto.');
    }
    return blob;
  }
}

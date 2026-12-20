import { useEffect, useState } from 'react';
import { sectorsApi, tagsApi } from '../api/endpoints';
import type { SectorListItem, TagListItem } from '../types/api';
import { PROGRAM_COLORS } from './programs';

/** Depois disso, quem abre um formulario busca a lista de novo (outra pessoa pode ter criado uma etiqueta). */
const FRESH_MS = 60_000;

/**
 * Lista do nucleo guardada na memoria da aba (etiquetas, setores): uma busca so para todas as telas abertas, e quem
 * cria, edita ou exclui atualiza todas. Some no "Sair" (`resetLabelLists`).
 */
function sharedList<T extends { id: string }>(load: () => Promise<T[]>) {
  let items: T[] | null = null;
  let loadedAt = 0;
  let pending: Promise<T[]> | null = null;
  const listeners = new Set<(items: T[]) => void>();

  function set(next: T[]) {
    items = next;
    loadedAt = Date.now();
    listeners.forEach((listener) => listener(next));
  }

  function refresh() {
    pending ??= load()
      .then((list) => {
        set(list);
        return list;
      })
      .finally(() => {
        pending = null;
      });
    return pending;
  }

  function useList() {
    const [state, setState] = useState<T[]>(items ?? []);
    useEffect(() => {
      listeners.add(setState);
      if (items) setState(items);
      if (!items || Date.now() - loadedAt > FRESH_MS) refresh().catch(() => undefined);
      return () => {
        listeners.delete(setState);
      };
    }, []);
    return state;
  }

  return {
    use: useList,
    refresh,
    /** Coloca ou troca um item (resposta de criar ou editar). */
    upsert(item: T) {
      const list = items ?? [];
      set(list.some((current) => current.id === item.id)
        ? list.map((current) => (current.id === item.id ? item : current))
        : [...list, item]);
    },
    remove(id: string) {
      set((items ?? []).filter((item) => item.id !== id));
    },
    reset() {
      items = null;
      loadedAt = 0;
    }
  };
}

export const tagList = sharedList<TagListItem>(tagsApi.list);
export const sectorList = sharedList<SectorListItem>(sectorsApi.list);

/** Etiquetas do nucleo, por nome. */
export const useTags = tagList.use;
/** Setores do nucleo, por nome. */
export const useSectors = sectorList.use;

export function resetLabelLists() {
  tagList.reset();
  sectorList.reset();
}

/** Ordem por nome, sem diferenca de acento nem de maiusculas (a mesma do servidor). */
export function byLabelName<T extends { name: string }>(a: T, b: T) {
  return fold(a.name).localeCompare(fold(b.name));
}

export function fold(text: string) {
  return text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim();
}

/** Cor para uma etiqueta ou setor novo: a primeira da paleta que ninguem usa ainda (sem o cinza). */
export function nextLabelColor(used: Array<{ color: string }>) {
  const palette = PROGRAM_COLORS.filter((color) => color.key !== 'gray');
  const free = palette.find((color) => !used.some((item) => item.color === color.key));
  return (free ?? palette[used.length % palette.length]).key;
}

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/**
 * Id do setor ou da etiqueta pedido na URL (`?setor=`, `?etiqueta=`). Aceita o id e, nos links antigos, o nome
 * ("Comunicacao" acha "Comunicação"); com a lista ainda chegando, o id vale como veio.
 */
export function labelFromParam<T extends { id: string; name: string }>(list: T[], param: string | null) {
  if (!param) return '';
  if (list.some((item) => item.id === param)) return param;
  const byName = list.find((item) => fold(item.name) === fold(param));
  if (byName) return byName.id;
  return GUID.test(param) ? param : '';
}

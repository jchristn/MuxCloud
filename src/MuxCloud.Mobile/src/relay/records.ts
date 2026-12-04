import type { Page, RequestBody } from '@mux/sdk/rest';
import { listAll, type MachineApi, type PageQuery } from './machineApi';

/** A configuration record as the generic editor holds it: the machine's own JSON object. */
export type RecordItem = Record<string, unknown>;

/** The four operations of one configuration collection, by the `@mux/sdk` group that serves it. */
export interface RecordOps {
  /** Every record (read a page at a time). */
  list: () => Promise<RecordItem[]>;
  create: (item: RecordItem) => Promise<unknown>;
  /** Replace one record (endpoints: change the fields sent, `PATCH`; a blank secret keeps the stored one). */
  replace: (id: string, item: RecordItem) => Promise<unknown>;
  remove: (id: string) => Promise<unknown>;
}

type Lister = (query: PageQuery) => Promise<Page<object>>;
type Writer = (body: RequestBody<object>) => Promise<unknown>;
type IdWriter = (id: string, body: RequestBody<object>) => Promise<unknown>;

function ops(list: Lister, create: Writer, replace: IdWriter, remove: (id: string) => Promise<unknown>): RecordOps {
  return {
    list: () => listAll(list) as Promise<RecordItem[]>,
    create: (item) => create(item),
    replace: (id, item) => replace(id, item),
    remove,
  };
}

/**
 * The record operations for a collection segment (`endpoints`, `mcp`, `prompts`, `subagents`, `hooks`, `commands`;
 * see lib/resources.ts), or null for any other segment.
 */
export function recordOps(api: MachineApi, segment: string): RecordOps | null {
  switch (segment) {
    case 'endpoints':
      return ops(
        (q) => api.endpoints.listEndpoints(q),
        (b) => api.endpoints.createEndpoint(b),
        (id, b) => api.endpoints.patchEndpoint(id, b),
        (id) => api.endpoints.deleteEndpoint(id),
      );
    case 'mcp':
      return ops(
        (q) => api.mcpServers.listMcpServers(q),
        (b) => api.mcpServers.createMcpServer(b),
        (id, b) => api.mcpServers.replaceMcpServer(id, b),
        (id) => api.mcpServers.deleteMcpServer(id),
      );
    case 'prompts':
      return ops(
        (q) => api.prompts.listPromptProfiles(q),
        (b) => api.prompts.createPromptProfile(b),
        (id, b) => api.prompts.replacePromptProfile(id, b),
        (id) => api.prompts.deletePromptProfile(id),
      );
    case 'subagents':
      return ops(
        (q) => api.subagents.listSubagents(q),
        (b) => api.subagents.createSubagent(b),
        (id, b) => api.subagents.replaceSubagent(id, b),
        (id) => api.subagents.deleteSubagent(id),
      );
    case 'hooks':
      return ops(
        (q) => api.plugins.listHooks(q),
        (b) => api.plugins.createHook(b),
        (id, b) => api.plugins.replaceHook(id, b),
        (id) => api.plugins.deleteHook(id),
      );
    case 'commands':
      return ops(
        (q) => api.plugins.listCustomCommands(q),
        (b) => api.plugins.createCustomCommand(b),
        (id, b) => api.plugins.replaceCustomCommand(id, b),
        (id) => api.plugins.deleteCustomCommand(id),
      );
    default:
      return null;
  }
}

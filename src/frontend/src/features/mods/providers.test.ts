import { describe, expect, it } from 'vitest';
import { parseGitHubInput, parseNexusModsInput, parseSteamWorkshopInput } from './providers';

const BANNERLORD = 1;

describe('parseNexusModsInput', () => {
  it.each([
    ['123', '123'],
    ['  42 ', '42'],
    ['https://www.nexusmods.com/mountandblade2bannerlord/mods/123', '123'],
    ['https://nexusmods.com/mountandblade2bannerlord/mods/123?tab=files', '123'],
    ['nexusmods.com/MountAndBlade2Bannerlord/mods/77/', '77'],
  ])('accepts %s', (input, id) => {
    expect(parseNexusModsInput(input, BANNERLORD)).toEqual({ id });
  });

  it('refuses a mod of another game and names the expected one', () => {
    const result = parseNexusModsInput(
      'https://www.nexusmods.com/skyrimspecialedition/mods/123',
      1,
    );
    expect(result).toHaveProperty('error');
    const error = (result as { error: string }).error;
    expect(error).toContain('skyrimspecialedition');
    expect(error).toContain('Mount & Blade II: Bannerlord');
  });

  it('accepts the other game when that game is the active tenant', () => {
    expect(parseNexusModsInput('https://www.nexusmods.com/rimworld/mods/9', 2)).toEqual({
      id: '9',
    });
  });

  it.each([
    'https://example.com/mountandblade2bannerlord/mods/123',
    'https://nexusmods.com.evil.example/mountandblade2bannerlord/mods/123',
    'https://www.nexusmods.com/mountandblade2bannerlord/collections/123',
    'mods/123',
    'abc',
    '',
  ])('rejects %s', (input) => {
    expect(parseNexusModsInput(input, BANNERLORD)).toHaveProperty('error');
  });
});

describe('parseSteamWorkshopInput', () => {
  it.each([
    ['2859238197', '2859238197'],
    ['https://steamcommunity.com/sharedfiles/filedetails/?id=2859238197', '2859238197'],
    ['https://steamcommunity.com/workshop/filedetails/?id=1&searchtext=x', '1'],
    ['steamcommunity.com/sharedfiles/filedetails/?searchtext=x&id=5', '5'],
  ])('accepts %s', (input, id) => {
    expect(parseSteamWorkshopInput(input)).toEqual({ id });
  });

  it.each([
    'https://example.com/?id=123',
    'https://www.nexusmods.com/mountandblade2bannerlord/mods/1?id=123',
    'https://steamcommunity.com.evil.example/sharedfiles/filedetails/?id=1',
    'https://steamcommunity.com/profiles/?id=1',
    'https://steamcommunity.com/sharedfiles/filedetails/',
    '?id=1',
  ])('rejects %s', (input) => {
    expect(parseSteamWorkshopInput(input)).toHaveProperty('error');
  });
});

describe('parseGitHubInput', () => {
  it.each([
    ['https://github.com/BUTR/Bannerlord.Harmony', 'BUTR/Bannerlord.Harmony'],
    ['BUTR/Bannerlord.Harmony', 'BUTR/Bannerlord.Harmony'],
  ])('accepts %s', (input, id) => {
    expect(parseGitHubInput(input)).toEqual({ id });
  });

  it('rejects text that is not a repository', () => {
    expect(parseGitHubInput('harmony')).toHaveProperty('error');
  });
});

; Désinstallation propre, incluse par BTOptimizer.iss.
;
; Désinstaller ne doit pas laisser Windows modifié sans le dire. Avant d'effacer quoi que ce soit :
;   1. on propose de remettre ce qu'ONYX a changé (« -revert onyx », tant que l'exe est encore là) ;
;   2. on retire les tâches planifiées, dans tous les cas : sans ONYX, elles ne lancent plus rien ;
;   3. on nettoie les données. Si Windows n'a pas été remis, l'état d'origine RESTE dans le dossier :
;      réinstaller ONYX permet alors encore de tout rétablir.
; Aucun redémarrage n'est imposé.

#ifndef TacheDemarrage
  #define TacheDemarrage "ONYXDemarrage"
#endif
#ifndef TacheGardien
  #define TacheGardien "BTOptimizerGuard"
#endif
#ifndef TacheOC
  #define TacheOC "BTOptimizerOC"
#endif
; Dossier de repli des données (AppPaths), quand « Program Files » n'est pas accessible en écriture.
#ifndef DossierRepli
  #define DossierRepli "{localappdata}\ONYX"
#endif

[Code]
// Texte affiché dans la langue de l'assistant.
function Dit(Fr, En: String): String;
begin
  if ActiveLanguage = 'english' then Result := En else Result := Fr;
end;

procedure RetireTache(Nom: String);
var
  Code: Integer;
begin
  // Tâche absente : schtasks rend 1, sans conséquence.
  Exec(ExpandConstant('{sys}\schtasks.exe'), '/delete /f /tn ' + Nom, '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function EstEtatOrigine(Nom: String): Boolean;
begin
  Result := (CompareText(Nom, 'bt-etat-origine.json') = 0) or (CompareText(Nom, 'bt-appliques.txt') = 0);
end;

function AQuelqueChoseARemettre(Dossier: String): Boolean;
begin
  Result := FileExists(Dossier + '\bt-etat-origine.json') or FileExists(Dossier + '\bt-appliques.txt');
end;

procedure NettoieDonnees(Dossier: String; GardeEtat: Boolean);
var
  FR: TFindRec;
  Chemin: String;
begin
  if FindFirst(Dossier + '\bt-*', FR) then
  try
    repeat
      Chemin := Dossier + '\' + FR.Name;
      if (FR.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then
      begin
        // bt-savoir contient les documents déposés par l'utilisateur : ils sont à lui.
        if CompareText(FR.Name, 'bt-savoir') <> 0 then
          DelTree(Chemin, True, True, True);
      end
      else if not (GardeEtat and EstEtatOrigine(FR.Name)) then
        DeleteFile(Chemin);
    until not FindNext(FR);
  finally
    FindClose(FR);
  end;
end;

// Inno cumule les [UninstallDelete] des versions installées avant : celles d'une version <= 16.20 effacent encore
// {app}\bt-*.txt et tout le dossier de repli. Ce qu'on garde change donc de nom le temps qu'elles passent.
procedure Abrite(Rentre: Boolean);
var
  Journal, Repli: String;
begin
  Journal := ExpandConstant('{app}\bt-appliques.txt');
  Repli := ExpandConstant('{#DossierRepli}');
  if Rentre then
  begin
    RenameFile(Journal, ExpandConstant('{app}\garde-appliques.tmp'));
    RenameFile(Repli, Repli + '-garde');
  end
  else
  begin
    RenameFile(ExpandConstant('{app}\garde-appliques.tmp'), Journal);
    RenameFile(Repli + '-garde', Repli);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  App: String;
  Remettre, GardeEtat: Boolean;
  Code: Integer;
begin
  if CurUninstallStep = usPostUninstall then Abrite(False);
  if CurUninstallStep <> usUninstall then Exit;
  App := ExpandConstant('{app}');
  GardeEtat := False;

  if AQuelqueChoseARemettre(App) then
  begin
    // En silencieux, personne ne peut répondre : on ne modifie Windows que sur demande (/RETABLIR=1).
    if UninstallSilent then
      Remettre := ExpandConstant('{param:RETABLIR|0}') = '1'
    else
      Remettre := MsgBox(Dit('Remettre Windows comme avant ONYX ?' + #13#10#13#10 +
        '« Oui » : ce qu''ONYX a changé est remis (optimisations, pilote NVIDIA, réseau, services, réglages de jeux). Une à deux minutes.' + #13#10 +
        '« Non » : les réglages restent en place. Réinstaller ONYX permettra encore de les annuler.',
        'Put Windows back the way it was before ONYX?' + #13#10#13#10 +
        '"Yes": what ONYX changed is restored (optimizations, NVIDIA driver, network, services, game settings). One to two minutes.' + #13#10 +
        '"No": the settings stay in place. Reinstalling ONYX will still let you undo them.'),
        mbConfirmation, MB_YESNO) = IDYES;

    GardeEtat := True;
    if Remettre then
    begin
      if not UninstallSilent then
        UninstallProgressForm.StatusLabel.Caption := Dit('Remise en état de Windows…', 'Restoring Windows…');
      if not Exec(App + '\{#AppExe}', '-revert onyx', App, SW_HIDE, ewWaitUntilTerminated, Code) then
        Code := -1;
      // 0 : tout est remis ; 3 : il n'y avait rien à remettre.
      GardeEtat := (Code <> 0) and (Code <> 3);
      if GardeEtat and not UninstallSilent then
        MsgBox(Dit('Une partie des réglages n''a pas pu être remise (code ' + IntToStr(Code) + ').' + #13#10#13#10 +
          'L''état d''origine est gardé dans « ' + App + ' » : réinstalle ONYX puis « Tout rétablir » pour réessayer.',
          'Some settings could not be restored (code ' + IntToStr(Code) + ').' + #13#10#13#10 +
          'The original state is kept in "' + App + '": reinstall ONYX, then use "Restore everything" to try again.'),
          mbError, MB_OK)
      else if (Code = 0) and not UninstallSilent then
        MsgBox(Dit('Windows est remis comme avant ONYX.' + #13#10 + 'Certains réglages finissent au prochain redémarrage, quand tu veux.',
          'Windows is back the way it was before ONYX.' + #13#10 + 'Some settings finish at the next restart, whenever you like.'),
          mbInformation, MB_OK);
    end;
  end;

  RetireTache('{#TacheDemarrage}');
  RetireTache('{#TacheGardien}');
  RetireTache('{#TacheOC}');

  NettoieDonnees(App, GardeEtat);
  NettoieDonnees(ExpandConstant('{#DossierRepli}'), GardeEtat);
  RemoveDir(ExpandConstant('{#DossierRepli}'));   // seulement s'il est vide
  Abrite(True);
end;

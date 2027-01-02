[Files]
; ============================================================================
;  Habillage de l'installateur : fenêtre sans bordure, 960 x 580, fond sombre.
;  Inclus par BTOptimizer.iss. Il faut « src\app.ico » à côté du dossier « installer ».
;
;  La jauge est celle d'Inno Setup (CurInstallProgressChanged) : octets réellement copiés,
;  aucun minuteur. Le bouton « Annuler » d'Inno reste visible pendant toute la copie.
;  Les pages de la première installation prennent le thème sombre d'Inno (WizardStyle, dans BTOptimizer.iss).
; ============================================================================

Source: "..\src\app.ico"; Flags: dontcopy noencryption

[Code]
const
  DROP_FOND = $080907;      // #070908, en BGR comme tout Inno Setup
  DROP_ENCRE = $E2EDF3;     // #F3EDE2
  DROP_DOUX = $ABB5B8;      // #B8B5AB
  DROP_OR = $42B9F5;        // #F5B942
  DROP_TRAIT = $353128;     // #283135
  DROP_TRANCHES = 60;

var
  DropScene, DropNix, DropPart: TBitmapImage;
  DropTranche: array[0..DROP_TRANCHES - 1] of TBitmapImage;
  DropDernier: Integer;
  DropPret: Boolean;

procedure DropPave(C: TCanvas; X1, Y1, X2, Y2, Couleur: Integer);
begin
  C.Pen.Color := Couleur;
  C.Brush.Color := Couleur;
  C.Rectangle(X1, Y1, X2, Y2);
end;

function DropImage(X, Y, L, H, Couleur: Integer): TBitmapImage;
begin
  Result := TBitmapImage.Create(WizardForm);
  Result.Parent := WizardForm;
  Result.Visible := False;
  Result.SetBounds(X, Y, L, H);
  Result.Bitmap.Width := L;
  Result.Bitmap.Height := H;
  DropPave(Result.Bitmap.Canvas, 0, 0, L, H, Couleur);
end;

// Peinte une seule fois : redessiner toute la fenêtre à chaque avancée la faisait clignoter.
procedure DropPeint(C: TCanvas);
var
  X: Integer;
begin
  X := ScaleX(72);
  DropPave(C, 0, 0, DropScene.Width, ScaleY(2), DROP_OR);
  C.Brush.Color := DROP_FOND;
  C.Font.Name := 'Segoe UI';
  C.Font.Style := [fsBold];
  C.Font.Size := 26;
  C.Font.Color := DROP_ENCRE;
  C.TextOut(X, ScaleY(262), 'ONYX {#SetupSetting("AppVersion")}');
  C.Font.Style := [];
  C.Font.Size := 11;
  C.Font.Color := DROP_DOUX;
  if WizardSilent then
    C.TextOut(X, ScaleY(326), Dit('Mise à jour en cours. ONYX se rouvre tout seul, tes réglages sont gardés.', 'Updating. ONYX reopens by itself, your settings are kept.'))
  else
    C.TextOut(X, ScaleY(326), Dit('Installation en cours. Aucun autre logiciel n''est installé.', 'Installing. No other software is installed.'));
end;

procedure DropAvance(Part: Integer);
var
  I: Integer;
  Texte: String;
begin
  if DropDernier = Part then Exit;
  DropDernier := Part;
  Texte := IntToStr(Part) + ' %';
  // En image et non en texte : le thème sombre d'Inno imposerait son propre fond gris.
  DropPave(DropPart.Bitmap.Canvas, 0, 0, DropPart.Width, DropPart.Height, DROP_FOND);
  DropPart.Bitmap.Canvas.TextOut(0, 0, Texte);
  WizardForm.Caption := 'ONYX - ' + Texte;   // lu par la barre des tâches et les lecteurs d'écran
  for I := 0 to DROP_TRANCHES - 1 do
    if DropTranche[I].Visible <> (I < Part * DROP_TRANCHES div 100) then
      DropTranche[I].Visible := not DropTranche[I].Visible;
  WizardForm.Update;   // peint tout de suite : un gros fichier peut occuper l'installateur un moment
end;

// L'écran de copie remplace les pages d'Inno ; seul « Annuler » reste par-dessus.
procedure DropMontre(Visible: Boolean);
begin
  if not DropPret then Exit;
  DropScene.Visible := Visible;
  DropNix.Visible := Visible;
  DropPart.Visible := Visible;
  WizardForm.OuterNotebook.Visible := not Visible;
  WizardForm.Bevel.Visible := False;
  if Visible then
    DropAvance(0);
end;

procedure InitializeWizard;
var
  I, L, Y: Integer;
begin
  WizardForm.BorderStyle := bsNone;
  WizardForm.ClientWidth := ScaleX(960);
  WizardForm.ClientHeight := ScaleY(580);
  WizardForm.Position := poScreenCenter;
  WizardForm.Color := DROP_FOND;

  DropScene := DropImage(0, 0, WizardForm.ClientWidth, WizardForm.ClientHeight, DROP_FOND);
  DropPeint(DropScene.Bitmap.Canvas);

  Y := WizardForm.ClientHeight - ScaleY(150);
  L := (WizardForm.ClientWidth - 2 * ScaleX(72)) div DROP_TRANCHES;
  for I := 0 to DROP_TRANCHES - 1 do
  begin
    DropPave(DropScene.Bitmap.Canvas, ScaleX(72) + I * L, Y, ScaleX(72) + (I + 1) * L - ScaleX(4), Y + ScaleY(18), DROP_TRAIT);
    DropTranche[I] := DropImage(ScaleX(72) + I * L, Y, L - ScaleX(4), ScaleY(18), DROP_OR);
  end;

  DropPart := DropImage(ScaleX(72), Y - ScaleY(42), ScaleX(110), ScaleY(34), DROP_FOND);
  DropPart.Bitmap.Canvas.Font.Name := 'Consolas';
  DropPart.Bitmap.Canvas.Font.Style := [fsBold];
  DropPart.Bitmap.Canvas.Font.Size := 18;
  DropPart.Bitmap.Canvas.Font.Color := DROP_OR;
  DropDernier := -1;

  ExtractTemporaryFile('app.ico');
  DropNix := TBitmapImage.Create(WizardForm);
  DropNix.Parent := WizardForm;
  DropNix.Visible := False;
  DropNix.SetBounds(ScaleX(72), ScaleY(104), ScaleX(128), ScaleX(128));
  InitializeBitmapImageFromIcon(DropNix, ExpandConstant('{tmp}\app.ico'), DROP_FOND, [256]);
  DropNix.Stretch := True;
  DropPret := True;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  DropMontre((CurPageID = wpInstalling) or (CurPageID = wpPreparing) and WizardSilent);
end;

procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
begin
  // « 100.0 » : Inno diviserait deux entiers en entier, et la jauge resterait à zéro.
  if DropPret and (MaxProgress > 0) then
    DropAvance(Trunc(100.0 * CurProgress / MaxProgress));
end;

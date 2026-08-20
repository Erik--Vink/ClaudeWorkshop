export interface RevealedTrait {
  unit: string;
  label: string;
  value: string;
}

export interface PersonaSummary {
  totalTraitUnits: number;
  remainingHiddenCount: number;
  revealed: RevealedTrait[];
}

export interface HintResponse {
  revealed: RevealedTrait[];
  newlyRevealed: RevealedTrait[];
  remainingHiddenCount: number;
  nothingLeft: boolean;
}

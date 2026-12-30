# Task 3: Dollhouse footprint bake — review fix

## Verification

```text
python -m unittest Tools.tests.test_bake_dollhouse_footprint Tools.tests.test_measure_dollhouse_footprint -v
```

```text
test_bake_does_not_fill_brown_gutter ... ok
test_bake_leaf_matches_new_canvas ... ok
test_identity_short_circuit_when_already_target_size ... ok
test_trimmed_plate_uses_half_beam_crop_before_fit ... ok
test_alpha_holes_column_is_not_slab ... ok
test_ceil_cells_rounds_up ... ok
test_cost_and_occupants_scale_half_up ... ok
test_flat_brown_column_is_slab ... ok
test_full_plate_keeps_current_width ... ok
test_magenta_holes_column_is_not_slab ... ok
test_noisy_interior_column_is_not_slab ... ok
test_non_brown_noisy_column_is_not_slab ... ok
test_side_slabs_shrink_width ... ok
test_table_row_uses_wider_skin ... ok
test_trimmed_interior_keeps_crop_when_no_full_beam ... ok

----------------------------------------------------------------------
Ran 15 tests in 0.559s

OK
```
-- Dedicated stored vehicle receipt mode. No source entity and no invented native health.
ALTER TABLE vehicle_evac_receipts
  MODIFY COLUMN destination int(11) NOT NULL CHECK (destination IN (1,2,3,4,5)),
  DROP CONSTRAINT CONSTRAINT_3,
  ADD CONSTRAINT CONSTRAINT_3 CHECK (
    (destination=2 AND dimension>0 AND slot>=0 AND position_after='' AND rotation_after='') OR
    (destination IN (1,3) AND dimension=0 AND slot=-1 AND position_after<>'' AND rotation_after<>'') OR
    (destination=4 AND garage_id=0 AND dimension=0 AND slot=-1 AND position_after<>'' AND rotation_after<>'') OR
    (destination=5 AND garage_id=0 AND dimension=0 AND slot=-1 AND position_after<>'' AND rotation_after<>'' AND source_position='' AND native_health_before=-1 AND db_position_before='' AND db_rotation_before='')
  );
